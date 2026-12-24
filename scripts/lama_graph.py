"""Builds PastTint/lama_graph.onnx from Carve/LaMa-ONNX lama_fp32.onnx.

DirectML refuses the five-dimensional MatMul of that file. Here the Fourier blocks are written with four-dimensional
MatMul only. The weights are not copied: they are read from lama.onnx, which must lie in the same folder.
usage: python lama_graph.py lama.onnx lama_graph.onnx"""
import sys,mmap,collections,tempfile,os
import numpy as np,onnx,onnxruntime as ort
from onnx import helper as h,numpy_helper as nh,TensorProto as T
src,dst=sys.argv[1:3]
tmp=os.path.join(tempfile.mkdtemp(),'a.onnx')
so=ort.SessionOptions();so.add_free_dimension_override_by_name('batch',1);so.graph_optimization_level=ort.GraphOptimizationLevel.ORT_ENABLE_BASIC;so.optimized_model_filepath=tmp;so.log_severity_level=3
ort.InferenceSession(src,so,providers=['CPUExecutionProvider'],disabled_optimizers=['ConvBNFusion','ConvAddFusion','ConvMulFusion','MatMulScaleFusion'])
m=onnx.load(tmp);g=m.graph
ini={i.name:i for i in g.initializer};new=[];extra={}
def const(name,a):
    if name not in extra: extra[name]=nh.from_array(a,name)
    return name
shapes={v.name:[d.dim_value for d in v.type.tensor_type.shape.dim] for v in onnx.shape_inference.infer_shapes(m).graph.value_info}
blocks={n.name.split('/fu/')[0]+'/fu/' for n in g.node if '/fu/' in n.name};done=set()
def block(p):
    ns=[n for n in g.node if n.name.startswith(p)];made={x for n in ns for x in n.output}
    x,={i for n in ns for i in n.input if i and i not in made and i not in ini}
    out,={i for n in g.node if not n.name.startswith(p) for i in n.input if i in made}
    conv,=[n for n in ns if n.op_type=='Conv']
    _,C,H,W=shapes[x];K=W//2+1;r=[]
    def op(t,i,o,**k): r.append(h.make_node(t,i,[p+o],p+o,**k)); return p+o
    k=np.arange(K);w=np.arange(W);y=np.arange(H);s=1/np.sqrt(H*W);f='float32'
    a=2*np.pi*np.outer(w,k)/W;b=2*np.pi*np.outer(y,y)/H;tag=f'{H}x{W}_'
    cw=const(tag+'cw',(np.cos(a)*s).astype(f));sw=const(tag+'sw',(np.sin(a)*s).astype(f));ch=const(tag+'ch',np.cos(b).astype(f));sh=const(tag+'sh',np.sin(b).astype(f))
    tw=np.full(K,2.0);tw[0]=1
    if W%2==0: tw[-1]=1
    iw=const(tag+'iw',(np.cos(a.T)*tw[:,None]*s).astype(f));jw=const(tag+'jw',(np.sin(a.T)*tw[:,None]*s).astype(f))
    A=op('MatMul',[x,cw],'A');B=op('MatMul',[x,sw],'B')
    re=op('Sub',[op('MatMul',[ch,A],'cA'),op('MatMul',[sh,B],'sB')],'re')
    im=op('Neg',[op('Add',[op('MatMul',[ch,B],'cB'),op('MatMul',[sh,A],'sA')],'imn')],'im')
    q=op('Concat',[re,im],'cat',axis=1)
    # the original alternates real and imaginary channels, here all real ones come first
    pin=const(f'perm{C}',np.r_[np.arange(C)*2,np.arange(C)*2+1].astype('int64'))
    cout=ini[conv.input[0]].dims[0] if conv.input[0] in ini else ini[conv.input[1]].dims[0]
    pout=const(f'perm{cout//2}',np.r_[np.arange(cout//2)*2,np.arange(cout//2)*2+1].astype('int64'))
    wt=op('Gather',[op('Gather',[conv.input[1],pin],'w1',axis=1),pout],'w2',axis=0);bi=op('Gather',[conv.input[2],pout],'bias',axis=0)
    z=op('Relu',[op('Conv',[q,wt,bi],'conv',kernel_shape=[1,1])],'act')
    r.append(h.make_node('Split',[z,const(f'split{cout//2}',np.array([cout//2]*2,'int64'))],[p+'R',p+'I'],p+'split',axis=1))
    P=op('Sub',[op('MatMul',[ch,p+'R'],'cR'),op('MatMul',[sh,p+'I'],'sI')],'P');Q=op('Add',[op('MatMul',[sh,p+'R'],'sR'),op('MatMul',[ch,p+'I'],'cI')],'Q')
    r.append(h.make_node('Sub',[op('MatMul',[P,iw],'Pc'),op('MatMul',[Q,jw],'Qs')],[out],p+'out'))
    return r
for n in g.node:
    if '/fu/' in n.name:
        p=n.name.split('/fu/')[0]+'/fu/'
        if p not in done: done.add(p);new+=block(p)
    else: new.append(n)
used={i for n in new for i in n.input};inits=[i for i in g.initializer if i.name in used]+[v for k,v in extra.items() if k in used]
fh=open(src,'rb');mm=mmap.mmap(fh.fileno(),0,access=mmap.ACCESS_READ);ext=0;out=[];small=0
for i in inits:
    raw=nh.to_array(i).tobytes();at=mm.find(raw) if len(raw)>=1024 and i.name not in extra else -1
    if at>=0:
        t=T(name=i.name,data_type=i.data_type,dims=i.dims,data_location=T.EXTERNAL)
        for k,v in(('location','lama.onnx'),('offset',str(at)),('length',str(len(raw)))): t.external_data.add(key=k,value=v)
        ext+=len(raw)
    else:
        t=nh.from_array(nh.to_array(i),i.name);small+=len(raw)
    out.append(t)
G=h.make_graph(new,'lama',list(g.input),list(g.output),out)
o=h.make_model(G,opset_imports=[h.make_opsetid('',17)],ir_version=8)
open(dst,'wb').write(o.SerializeToString());print('blocks',len(done),'external MB',ext/1e6,'inside MB',small/1e6,'file',os.path.getsize(dst),collections.Counter(n.op_type for n in new))

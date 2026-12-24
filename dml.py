import re,urllib.request,time,traceback,sys,numpy as np,onnxruntime as o
print(o.__version__,o.get_available_providers(),flush=True)
s=open('PastTint/Core/Assets.vb',encoding='utf8').read()
url={m[1]:'https://huggingface.co/'+m[2] for m in re.finditer(r'\.Id = "(\w+)"[^}]*?\.Url = Hf & "([^"]+)"',s,re.S)}
r=np.random.default_rng(1)
def smooth(*sh):
    y,x=np.mgrid[0:sh[-2],0:sh[-1]];return (np.stack([0.5+0.4*np.sin(x/(20+7*c)+y/(31-5*c)) for c in range(sh[1])])[None]+r.normal(0,.02,sh)).clip(0,1).astype('f')
mask=np.zeros((1,1,512,512),'f');mask[:,:,200:215,50:450]=1
feed={'scratch':[smooth(1,1,512,384)*2-1],'lama':[smooth(1,3,512,512),mask],'yunet':[smooth(1,3,640,640)*255],'gfpgan':[smooth(1,3,512,512)*2-1],'x4plus':[smooth(1,3,64,64)],'x4fast':[smooth(1,3,64,64)],'vivid':[np.repeat(smooth(1,1,512,512),3,1)],'light':[np.repeat(smooth(1,1,512,512),3,1)]}
dims={'scratch':{'h':512,'w':384},'lama':{'batch':1},'x4plus':{'h':64,'w':64},'x4fast':{'batch_size':1,'height':64,'width':64}}
for d in range(4):
    try:
        so=o.SessionOptions();so.log_severity_level=3
        if d==0: urllib.request.urlretrieve(url['yunet'],'yunet.onnx')
        ss=o.InferenceSession('yunet.onnx',so,providers=[('DmlExecutionProvider',{'device_id':d,'skip_software_device_check':'True'}),'CPUExecutionProvider']);print('ADAPTER',d,ss.get_providers(),flush=True)
        if 'DmlExecutionProvider' in ss.get_providers(): dev=d;break
    except Exception as ex: print('ADAPTER',d,str(ex)[:300],flush=True)
for n,f in feed.items():
    p=n+'.onnx';urllib.request.urlretrieve(url[n],p)
    def go(prov,fix):
        so=o.SessionOptions();so.enable_mem_pattern=False;so.enable_cpu_mem_arena=False;so.log_severity_level=3
        if fix:
            for k,v in dims.get(n,{}).items(): so.add_free_dimension_override_by_name(k,v)
        t=time.time();ss=o.InferenceSession(p,so,providers=prov);a=time.time()-t
        d={i.name:x for i,x in zip(ss.get_inputs(),f)};t=time.time();out=ss.run(None,d);b=time.time()-t
        return out,a,b,ss.get_providers()
    ref,a,b,_=go(['CPUExecutionProvider'],False);print(n,'cpu load %.1f run %.1f'%(a,b),flush=True)
    for fix in (False,True):
        try:
            out,a,b,pr=go([('DmlExecutionProvider',{'device_id':dev,'skip_software_device_check':'True'}),'CPUExecutionProvider'],fix)
            e=max(float(np.nanmax(np.abs(x-y))) for x,y in zip(ref,out));sc=max(float(np.abs(x).max()) for x in ref);print('   dml fixed=%s load %.1f run %.1f maxdiff %.4f of %.2f nan %s %s'%(fix,a,b,e,sc,any(np.isnan(x).any() for x in out),pr),flush=True)
        except Exception as ex: print('   dml fixed=%s FAILED %s'%(fix,str(ex)[:900]),flush=True)

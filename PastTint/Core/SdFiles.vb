''' <summary>The builds of stable-diffusion.cpp for NVIDIA cards, other cards and PCs without one. All of the same version.</summary>
Public Module SdFiles
    Private Const Base As String = "https://github.com/leejet/stable-diffusion.cpp/releases/download/master-1307-0a45f1e/"

    Public ReadOnly Packages As Asset() = {
        New Asset With {.Id = "sd-cuda", .Title = "stable-diffusion.cpp (NVIDIA)", .Folder = "sd-cuda", .Size = 450331959, .UnpackAll = True,
            .Url = Base & "sd-master-0a45f1e-bin-win-cuda12-x64.zip", .Sha256 = "b5af0f0f6ef5e758646ff217bada1ac2a922890c9ffab1871120efcd1a9f51c7"},
        New Asset With {.Id = "sd-cudart", .Title = "CUDA 12", .Folder = "sd-cuda", .Size = 563452046, .UnpackAll = True,
            .Url = Base & "cudart-sd-bin-win-cu12-x64.zip", .Sha256 = "fe20366827d357c00797eebb58244dddab7fd9a348d70090c3871004c320f38d"},
        New Asset With {.Id = "sd-vulkan", .Title = "stable-diffusion.cpp (Vulkan)", .Folder = "sd-vulkan", .Size = 32977078, .UnpackAll = True,
            .Url = Base & "sd-master-0a45f1e-bin-win-vulkan-x64.zip", .Sha256 = "c5243240d92027d2b59e835e8e863d83bfad5494b2ba551707189767ef56b8f8"},
        New Asset With {.Id = "sd-cpu", .Title = "stable-diffusion.cpp", .Folder = "sd-cpu", .Size = 20744200, .UnpackAll = True,
            .Url = Base & "sd-master-0a45f1e-bin-win-cpu-x64.zip", .Sha256 = "c607a9bff99c0c654561e666a26d95d266e559fca16b997b6eae28b244c137d8"}}
End Module

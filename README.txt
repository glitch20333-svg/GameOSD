GameOSD
Requires Windows 10/11 and the .NET 8 SDK.
Run from an Administrator terminal:  dotnet run -c Release
Make an exe:  dotnet publish -c Release -r win-x64 --self-contained

Hotkeys: Ctrl+Shift+O show/hide, Ctrl+Shift+M move, Ctrl+Shift+Q quit
Shows only over full-screen or borderless D3D apps (not windowed, not the desktop). FPS covers DirectX 9-12; Vulkan/OpenGL may show "--".
CPU temperature may need the PawnIO driver installed.
Frame generation: FPS = presented frames; REAL = rendered frames (needs a game with NVIDIA Reflex markers).
Driver or external frame generation (AFMF, Smooth Motion, Lossless Scaling) is not counted.

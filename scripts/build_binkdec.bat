@echo off
rem Builds the libbinkdec native decoder (binkdec.dll, video+audio for the
rem original game .bik intro files) into external\x64\. Uses MSVC (cl.exe)
rem when available and falls back to a clang/LLVM (MinGW-w64 target)
rem toolchain otherwise. Skipped when the dll already exists.

setlocal

set ROOT=%~dp0..
set SRC=%ROOT%\external\libbinkdec
set OUT=%ROOT%\external\x64\binkdec.dll

if exist "%OUT%" (
    echo [build_binkdec] binkdec.dll already up to date.
    exit /b 0
)

if not exist "%SRC%\src\interface.cpp" (
    echo [build_binkdec] sources missing: %SRC%
    exit /b 1
)

rem ---------------------------------------------------------------- msvc path
set VSWHERE="%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"

for /f "usebackq tokens=*" %%i in (`%VSWHERE% -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath 2^>nul`) do set VS_PATH=%%i

if defined VS_PATH (
    set VC_TOOLS_DIR=%VS_PATH%\VC\Tools\MSVC

    for /f "delims=" %%d in ('dir /b /ad-h "%VC_TOOLS_DIR%" 2^>nul') do set MSVC_VER=%%d

    if defined MSVC_VER if exist "%VC_TOOLS_DIR%\%MSVC_VER%\bin\Hostx64\x64\cl.exe" goto :msvc
)

rem ------------------------------------------------------------- clang path
set CLANG_EXE=-

for /f "delims=" %%f in ('where clang.exe 2^>nul') do if "%CLANG_EXE%" == "-" set CLANG_EXE=%%f

if "%CLANG_EXE%" == "-" if exist "%USERPROFILE%\.local\share\retcomm\toolchains\cmake-clang-v1\latest\bin\gcc.exe" set CLANG_EXE=%USERPROFILE%\.local\share\retcomm\toolchains\cmake-clang-v1\latest\bin\gcc.exe

if "%CLANG_EXE%" == "-" (
    echo [build_binkdec] no MSVC or clang/gcc toolchain found - intros stay disabled.
    exit /b 0
)

rem runtime libs live in the toolchain's x86_64-w64-mingw32\lib folder
for %%f in ("%CLANG_EXE%") do set RT_DIR=%%~dpf..\x86_64-w64-mingw32\lib\

set CLANGXX_EXE=%CLANG_EXE:bin\gcc.exe=bin\clang++.exe%
if not exist "%CLANGXX_EXE%" set CLANGXX_EXE=%CLANG_EXE:bin\clang.exe=bin\clang++.exe%

echo [build_binkdec] building with clang: %CLANGXX_EXE%

pushd "%SRC%"

rem C pass (compile as C: a C++ pass would mangle the symbols)
"%CLANG_EXE%" -O2 -DBINKDEC_EXPORT -I "%SRC%\include" -I "%SRC%\interface" -c ^
    src\avfft.c src\dct.c src\dct32.c src\fft.c src\mdct.c src\rdft.c || goto :clangfail

rem C++ pass
"%CLANGXX_EXE%" -std=c++20 -O2 -DBINKDEC_EXPORT -I "%SRC%\include" -I "%SRC%\interface" -c ^
    src\BinkAudio.cpp src\BinkDecoder.cpp src\BinkVideo.cpp src\BitReader.cpp ^
    src\FileStream.cpp src\HuffmanVLC.cpp src\interface.cpp src\Util.cpp || goto :clangfail

rem link a self-contained dll: static libc++ + libc++abi from the toolchain
"%CLANGXX_EXE%" -shared -static -o "%OUT%" ^
    avfft.o dct.o dct32.o fft.o mdct.o rdft.o ^
    BinkAudio.o BinkDecoder.o BinkVideo.o BitReader.o ^
    FileStream.o HuffmanVLC.o interface.o Util.o ^
    "%RT_DIR%libc++.a" "%RT_DIR%libc++abi.a" || goto :clangfail

del *.o 2>nul
popd

echo [build_binkdec] built %OUT%
exit /b 0

:clangfail
echo [build_binkdec] compilation failed - intros stay disabled.
del *.o 2>nul
popd
exit /b 1

:msvc
echo [build_binkdec] building with MSVC
pushd "%SRC%"

"%VC_TOOLS_DIR%\%MSVC_VER%\bin\Hostx64\x64\cl.exe" /nologo /O2 /std:c++20 /MP /LD /MT ^
    /Fe"%OUT%" /DBINKDEC_EXPORT ^
    /I "%SRC%\include" /I "%SRC%\interface" ^
    /Tc "%SRC%\src\*.c" /Tp "%SRC%\src\*.cpp" || goto :msvcfail

popd

echo [build_binkdec] built %OUT%
exit /b 0

:msvcfail
echo [build_binkdec] compilation failed - intros stay disabled.
exit /b 1

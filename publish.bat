@echo off
chcp 65001 >nul
echo ========================================
echo 抖音直播伴侣监控 - 打包发布脚本
echo ========================================
echo.

REM Step 1: Publish self-contained single-file exe
echo [1/3] 编译发布独立 exe...
dotnet publish src/DouyinMonitor.UI/DouyinMonitor.UI.csproj ^
    -c Release -r win-x64 ^
    --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:EnableCompressionInSingleFile=true ^
    -p:DebugType=none ^
    -p:DebugSymbols=false ^
    -o publish

if %errorlevel% neq 0 (
    echo ❌ 发布失败！
    pause
    exit /b %errorlevel%
)
echo ✅ 编译完成

REM Step 2: Copy supporting files
echo [2/3] 复制配套文件...
copy /Y config.example.json publish\config.json >nul
xcopy /E /I /Y templates publish\templates >nul
copy /Y README.md publish\ >nul

REM Create empty folders
mkdir publish\screenshots 2>nul
mkdir publish\logs 2>nul
echo ✅ 配套文件已复制

REM Step 3: Create zip
echo [3/3] 创建分发压缩包...
powershell -Command "Compress-Archive -Path publish\* -DestinationPath DouyinMonitor_v1.0.zip -Force"
echo ✅ 打包完成

echo.
echo ========================================
echo   📦 分发文件已就绪：
echo   publish\DouyinMonitor.UI.exe  (独立exe，无需安装)
echo   DouyinMonitor_v1.0.zip       (可分享的压缩包)
echo ========================================
pause

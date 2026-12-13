@echo off
setlocal
cd /d "%~dp0"
echo === PassSecure2: testar e gerar o .exe ===
where dotnet >nul 2>nul
if errorlevel 1 (
  echo.
  echo O .NET 10 SDK nao esta instalado. Abra o Terminal do Windows e rode:
  echo     winget install Microsoft.DotNet.SDK.10
  echo Depois feche o terminal e rode este build.bat de novo.
  pause
  exit /b 1
)
echo [1/3] Rodando os testes... (resultado em build-log.txt)
dotnet test tests\PassSecure2.Core.Tests -c Release > build-log.txt 2>&1
if errorlevel 1 (
  type build-log.txt
  echo.
  echo OS TESTES FALHARAM. O .exe antigo foi mantido. Avise o Claude: o erro esta em build-log.txt
  pause
  exit /b 1
)
echo Testes OK.
echo Checando vulnerabilidades conhecidas nas bibliotecas...
dotnet list PassSecure2.sln package --vulnerable --include-transitive > vuln-log.txt 2>&1
findstr /C:"has the following vulnerable packages" vuln-log.txt >nul
if not errorlevel 1 (
  type vuln-log.txt
  echo.
  echo ATENCAO: ha biblioteca com vulnerabilidade conhecida. Avise o Claude: detalhes em vuln-log.txt
  pause
)
:waitclose
tasklist /FI "IMAGENAME eq PassSecure2.exe" 2>nul | find /I "PassSecure2.exe" >nul
if not errorlevel 1 (
  echo.
  echo O PassSecure2 esta rodando - icone de escudo na bandeja, perto do relogio.
  echo Clique com o botao direito no icone, escolha Sair e depois aperte uma tecla aqui.
  pause >nul
  goto waitclose
)
echo [2/3] Gerando publish\PassSecure2.exe ...
dotnet publish src\PassSecure2.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish >> build-log.txt 2>&1
if errorlevel 1 (
  type build-log.txt
  echo.
  echo A GERACAO DO .EXE FALHOU. Avise o Claude: o erro esta em build-log.txt
  pause
  exit /b 1
)
echo [3/3] Gerando o instalador (release\PassSecure-Setup-...exe) ...
set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" (
  echo Inno Setup nao encontrado. Para gerar o instalador rode:  winget install JRSoftware.InnoSetup
  echo O .exe solto em publish\ foi gerado normalmente.
) else (
  "%ISCC%" /Qp installer\PassSecure2.iss >> build-log.txt 2>&1
  if errorlevel 1 (
    echo A GERACAO DO INSTALADOR FALHOU. Avise o Claude: o erro esta em build-log.txt
  ) else (
    echo Instalador pronto na pasta release\
  )
)
echo.
echo PRONTO: publish\PassSecure2.exe atualizado.
pause

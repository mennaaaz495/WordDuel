@echo off
setlocal
pushd "%~dp0" || exit /b 1
where py >nul 2>&1
if errorlevel 1 goto python
py -3 duel.py %*
goto done
:python
python duel.py %*
:done
set "CODE=%ERRORLEVEL%"
popd
exit /b %CODE%


@echo off
cd /d "%~dp0"
title UTTVR Web (offline) - dong cua so nay de tat
echo Mo trinh duyet: http://127.0.0.1:8778/?offline=1
node .\Documentation\PlatformCompatibility\WebTests\serve.mjs .\Vuild 8778
pause

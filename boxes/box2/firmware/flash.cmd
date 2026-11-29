@echo off
rem Puts dmxbox2.uf2 (build.cmd makes it) onto a dmxbox 2, with the steps of
rem firmware\rp2040\flash.cmd, which all RP2040 boxes share.
call "%~dp0..\..\..\firmware\rp2040\flash.cmd" "%~dp0dmxbox2.uf2"

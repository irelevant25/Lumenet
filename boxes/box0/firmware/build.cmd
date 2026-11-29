@echo off
rem Builds the firmware of dmxbox 0: dmxbox0.uf2, next to this file. The firmware is
rem the one all RP2040 boxes share (firmware\rp2040); box.h here makes it box 0's.
call "%~dp0..\..\..\firmware\rp2040\build.cmd" 0 %*

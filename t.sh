#!/bin/bash
# 빌드 + 시험 (+ 오래 돌리기를 함께)   bash t.sh [soak 분] [시드 수]
cd "$(dirname "$0")"; mkdir -p out; dotnet build tests/Tests.csproj -c Release -nologo -v q -o out/tests > out/build.txt 2>&1 || { grep error out/build.txt | sort -u | head; exit 1; }
timeout 110 out/tests/JustPin.Tests.exe > out/t.txt 2>&1 & 
[ -n "$1" ] && { timeout 110 out/tests/JustPin.Tests.exe soak $1 ${2:-12} ${3:-1} > out/soak.txt 2>&1 & }
timeout 60 out/tests/JustPin.Tests.exe shots > out/shots.txt & wait
grep -v "  ok " out/t.txt; [ -n "$1" ] && cat out/soak.txt; exit 0

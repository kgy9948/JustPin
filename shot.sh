#!/bin/bash
# (개발용) 빌드하고 화면을 PNG 로 저장   bash shot.sh <폴더> <화면,화면…> [추가 인수]
cd "$(dirname "$0")"; dotnet build JustPin.csproj -c Release -nologo -v q -o out/app 2>&1 | grep -E "error" | sort -u | cut -c1-240 | head -20; [ ${PIPESTATUS[0]} = 0 ] || exit 1
rm -f "$TEMP/justpin-dev-error.txt"; d=$1; o=$2; shift 2; timeout 110 ./out/app/JustPin.exe --shot "$d" --only "$o" "$@" || { echo rc=$?; cut -c1-1200 "$TEMP/justpin-dev-error.txt"; }; ls "$d"

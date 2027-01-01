# JustPin

(옛 이름: PinbNow · Formerly PinbNow)

**밤 장터 핀볼 — 한 화면에 다 보이는 테이블, 키 몇 개, 그리고 큰잔치.**
**A night-market pinball for Windows — the whole table on one screen, a few keys, and a grand feast.**

**[🌐 웹사이트 · Website](https://kgy9948.github.io/JustPin/)** · [다운로드 · Download](../../releases/latest)

![JustPin](docs/img/jackpot-dark.png)

예전 PC 핀볼처럼 테이블 전체가 비스듬히 한눈에 보이고 바로 칠 수 있는 게임입니다. 테이블 · 규칙 · 그림 · 소리 · 음악 · 코드는 모두 새로 만들었습니다 (다른 핀볼의 파일이나 디자인을 쓰지 않음).

## 조작 · Controls
| 하는 일 · Action | 키 · Keys | 게임패드 (Xbox) |
|---|---|---|
| 왼쪽 플리퍼 · Left flipper | `F` / `←` | LB · LT |
| 오른쪽 플리퍼 · Right flipper | `J` / `→` | RB · RT |
| 쏘기 (누르고 있다 놓기) · Plunger (hold, release) | `Space` / `↓` | A |
| 흔들기 왼쪽 · 오른쪽 · 위 · Nudge | `S` · `L` · `↑`/`H` | X · B · Y, 왼쪽 스틱 |
| 멈춤 · Pause / 전체 화면 · Full screen | `Esc` / `F11` | Start |

키는 설정 › 게임 · 조작에서 모두 바꿀 수 있습니다.

## 등불 장터 테이블 · The Lantern Market table
- **가게 다섯 곳**: 호떡 굽기 · 연날리기 · 탈놀이 · 떡메치기 · 등 달기. 가운데 우물에 공을 넣으면 불 켜진 가게가 시작됩니다. 다섯 곳을 다 돌면 공 넷의 **큰잔치**.
- **불꽃놀이**: 등 표적 넷을 넘기고 우물에 공을 모으면 공 셋. 경사로가 잭팟, 네 번이면 우물에 5배 슈퍼 잭팟.
- **기술 발사** · **콤보** · **공 살리기** · **보너스 공** · 숨은 요소 셋.
- 옆 판의 **지금 노릴 곳**과 테이블 화살표가 다음 목표를 알려 줍니다.

## 놓친 공 다시 치기 · Retry lost balls (1.3)
![놓친 공 다시 치기](docs/img/retry-dark.png)

게임이 끝나면 공을 놓친 순간을 골라, 놓치기 2.5 ~ 8초 전으로 **공의 속도 · 회전 · 플리퍼까지 똑같이** 되돌아갑니다. 잠깐 멈췄다가 천천히 풀리고, 놓치면 바로 같은 순간으로 돌아옵니다. 저장된 **다시 보기**를 보다가 아무 순간에서나 이어 칠 수도 있습니다. 한 판은 단추를 누른 시각만 적으므로 1분에 1 KB 도 되지 않습니다.
*Pick a moment you lost a ball and go back 2.5 to 8 seconds, with the ball's exact speed and spin, as often as you like. Or take over from any point of a saved replay.*

## 방식 · Modes
보통 (공 3 · 5개) · 제한 시간 3분 · **과녁 잇기** (켜진 과녁을 시계가 다 되기 전에) · **오늘의 판** (날짜마다 같은 과녁 차례) · 한 PC 에서 2–4명 번갈아 하기 · 연습 (테이블을 눌러 공을 놓고 끌어서 속도를 정한 뒤 되풀이, 1/2 · 1/4 속도). 최고 점수와 통계를 저장합니다.

## 만든 방법 · How it works
- **물리**: 1ms 고정 간격, 벽 · 호 · 기둥 · 움직이는 플리퍼에 닿는 순간을 계산(연속 충돌). 공의 3차원 회전과 마찰, 높이가 있는 경사로. 화면 주사율과 무관하게 같은 입력이면 같은 결과.
- **화면**: Direct3D 11 (HDR · 그림자 · 점광원 · 블룸), 화면을 낼 수 있는 가장 늦은 순간에 그려 지연을 줄임. 그래픽 장치가 없으면 소프트웨어(WARP)로.
- **입력**: 전용 스레드가 약 1ms 마다 읽고 누른 시각을 물리에 그대로 넣음.
- **소리**: 효과음과 네 곡을 켤 때 합성 (WASAPI).
- 추가 DLL 없음 — .NET Framework 4.8 (Windows 에 들어 있음).
- 번쩍임 줄이기 · 흔들림 줄이기 · 심플 다크 / 심플 라이트 / 자동 · 한국어 / English.

## 빌드와 시험 · Build and test
```
dotnet build JustPin.csproj -c Release
bash t.sh              # 물리 · 규칙 시험 · physics and rule tests
bash t.sh 100 12       # + 컴퓨터가 100분 × 12판 묶음을 오래 플레이 · long bot soak
JustPin.exe --drive out/d        # 실제 창에서 메뉴 · 게임을 자동으로 눌러 보는 시험
JustPin.exe --bench 20 out/b.txt # 프레임 시간 · 메모리
JustPin.exe --shaders src/App/shaders.bin  # shaders.hlsl 을 고친 뒤 다시 번역
```

MIT License · NAMU.LABS · kgy9948@naver.com

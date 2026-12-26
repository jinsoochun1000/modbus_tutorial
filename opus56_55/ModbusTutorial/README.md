# Modbus TCP 튜토리얼

장비 없이 PC 한 대로 Modbus TCP를 배우는 콘솔 프로그램입니다.
프로그램 안에 가상 온실 제어기(Slave)가 들어 있어, 읽기와 쓰기부터 오류 처리까지 실제 TCP 통신으로 실습합니다.

C#은 알지만 Modbus는 처음인 개발자를 대상으로 합니다.

## 준비물

- Windows, .NET 10 SDK 이상 (Visual Studio 2026에서는 `ModbusTutorial.csproj`를 엽니다)
- NuGet 패키지는 NModbus 3.0.83 하나이며, 처음 빌드할 때 자동으로 내려받습니다.

## 실행 방법

`ModbusTutorial` 폴더에서 실행합니다.

| 명령 | 동작 |
|---|---|
| `dotnet run` | Slave를 같은 프로세스에서 시작하고 Lesson 메뉴를 표시 |
| `dotnet run -- server` | Slave만 실행 (Ctrl+C로 종료) |
| `dotnet run -- client` | Slave 없이 메뉴만 실행 |

처음에는 `dotnet run`으로 시작하십시오.
Master와 Slave가 별개의 프로그램이라는 것을 확인하려면 터미널 2개에서 `server`를 먼저, `client`를 나중에 실행합니다.

접속 정보는 `127.0.0.1:5020`, Unit ID `1`이며 `ModbusSettings.cs`에 모여 있습니다.

## Lesson 목록

| 번호 | 제목 | 배우는 내용 |
|---|---|---|
| 1 | Modbus 기초 | Master/Slave, 4가지 영역, Function Code, TCP와 RTU의 차이 |
| 2 | 원시 프레임 읽기 | FC 03 요청을 직접 만들고 응답을 바이트별로 해석 |
| 3 | NModbus로 읽기 | FC 01, 02, 03, 04 |
| 4 | NModbus로 쓰기 | FC 05, 06, 15, 16과 다시 읽어 확인하기 |
| 5 | 데이터 형식 변환 | 음수 int16, 배율, float32, 워드 순서 |
| 6 | 오류 처리 | 예외 응답, 타임아웃, 연결 실패 구분 |
| 7 | 폴링 모니터 | 1초 주기 읽기, F키로 환기팬 전환, Q키로 끝내기 |

순서대로 보는 것을 권하지만, 각 Lesson은 따로 실행해도 됩니다.
Lesson 4와 5는 끝날 때 바꾼 값을 되돌립니다. Lesson 7에서 바꾼 환기팬 상태는 그대로 남습니다.

## 메모리 맵

주소는 모두 0부터 시작하는 프로토콜 주소입니다.

| 영역 | 주소 | 이름 | 형식 | 초기값 | 접근 |
|---|---|---|---|---|---|
| Coil | 0 | 환기팬 | bool | false | R/W |
| Coil | 1 | 급수펌프 | bool | false | R/W |
| Coil | 2 | 조명 | bool | true | R/W |
| Discrete Input | 0 | 출입문 열림 | bool | false | R |
| Discrete Input | 1 | 물탱크 부족 | bool | true | R |
| Input Register | 0 | 현재 온도 | int16, 0.1°C 단위 | 235 (23.5°C) | R |
| Input Register | 1 | 현재 습도 | uint16, 0.1% 단위 | 600 (60.0%) | R |
| Holding Register | 0 | 목표 온도 | int16, 0.1°C 단위 | 250 (25.0°C) | R/W |
| Holding Register | 1 | 목표 습도 | uint16, 0.1% 단위 | 650 (65.0%) | R/W |
| Holding Register | 2~3 | 보정 계수 | float32, 상위 워드 먼저 | 23.5 (`0x41BC`, `0x0000`) | R/W |

- 현재 온도는 1초마다 바뀝니다. 환기팬이 켜져 있으면 0.1°C 내려가고, 꺼져 있으면 0.1°C 올라갑니다. 범위는 -5.0~40.0°C입니다.
- 표에 없는 주소를 요청하면 예외 코드 02(Illegal Data Address)로 응답합니다.
- 값은 메모리에만 있으므로 Slave를 다시 시작하면 초기값으로 돌아갑니다.

## 자주 나는 오류와 해결법

| 증상 | 원인 | 해결 |
|---|---|---|
| `5020 포트를 열 수 없습니다` | 튜토리얼이 이미 실행 중이거나 다른 프로그램이 포트를 사용 | `server`가 실행 중이면 `client`로 실행합니다. 아니면 `netstat -ano \| findstr :5020`으로 프로그램을 찾아 종료하거나 `ModbusSettings.cs`의 `Port`를 바꿉니다. |
| `Slave에 연결하지 못했습니다` | `client`만 실행했고 Slave가 없음 | 다른 터미널에서 `dotnet run -- server`를 먼저 실행합니다. |
| `제한 시간 안에 응답이 없습니다` | Unit ID가 다르거나 Slave가 멈춤 | Unit ID와 Slave 상태를 확인합니다. |
| `예외 코드 02` | 메모리 맵에 없는 주소, 또는 시작 주소 + 개수가 범위를 벗어남 | 0부터 시작하는 주소인지, 개수가 맞는지 확인합니다. |
| Visual Studio에서 F5로 실행하면 `InvalidModbusRequestException`에서 멈춤 | 오류가 아님. Slave가 예외 02 응답을 만들려고 던진 예외를 디버거가 먼저 보여 준 것 | F5(계속)를 누르면 이어서 실행됩니다. 계속 멈추면 예외 설정 창에서 이 예외의 중단을 끄거나 Ctrl+F5로 실행합니다. |
| 온도가 6500°C 근처로 표시됨 | 음수를 ushort로 해석 | `RegisterConverter.ToInt16`으로 변환합니다. |
| float 값이 0에 가깝거나 터무니없이 큼 | 워드 순서가 반대 | 상위 워드와 하위 워드의 순서를 바꿔 봅니다. |
| Lesson 7에서 키가 듣지 않음 | 한글 입력 상태 | 한/영 키를 눌러 영문으로 바꿉니다. |
| 빌드할 때 `ModbusTutorial.exe`를 복사할 수 없음 | 프로그램이 실행 중이라 파일이 잠김 | 실행 중인 튜토리얼을 종료하고 다시 빌드합니다. |

## 파일 구조

```text
ModbusTutorial/
├─ Program.cs                  실행 인자 처리, 메뉴
├─ ModbusSettings.cs           IP, 포트, Unit ID, 타임아웃, 주소 상수
├─ Slave/
│  ├─ GreenhouseSlave.cs       Slave 시작과 종료, 시뮬레이션
│  └─ GreenhouseDataStore.cs   데이터 저장, 주소 범위 검사
├─ Common/
│  ├─ RawModbusClient.cs       Lesson 2용 프레임 생성과 해석
│  ├─ RegisterConverter.cs     int16, float32 변환
│  └─ ConsoleUi.cs             제목, 표, HEX, 오류 출력
└─ Lessons/
   ├─ ILesson.cs
   └─ Lesson01.cs ~ Lesson07.cs
```

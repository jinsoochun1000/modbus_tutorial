using ModbusTutorial.Common;

namespace ModbusTutorial.Lessons;

public sealed class Lesson01 : ILesson
{
    public int Number => 1;

    public string Title => "Modbus 기초";

    public Task RunAsync(CancellationToken cancellationToken)
    {
        ConsoleUi.Section("학습 목표");
        ConsoleUi.Lines(
            "Master와 Slave의 역할을 구분하고,",
            "4가지 데이터 영역과 Function Code의 관계를 설명할 수 있다.");

        ConsoleUi.Section("개념 설명");
        ConsoleUi.Lines(
            "Modbus는 산업용 장비가 값을 주고받는 요청/응답 방식의 프로토콜입니다.",
            "- Master(Client): 먼저 요청을 보내는 쪽. PC, PLC, HMI 등",
            "- Slave(Server) : 요청을 받아야만 응답하는 쪽. 센서, 제어기 등",
            "Slave는 먼저 말을 걸지 않습니다. 값이 바뀐 것을 알려면 Master가 계속 물어봐야 합니다.",
            "이렇게 주기적으로 묻는 것을 폴링(polling)이라고 합니다. (Lesson 7)",
            "Function Code(FC)는 '어느 영역에 무엇을 할지'를 나타내는 번호입니다.");

        ConsoleUi.Section("실행");
        ConsoleUi.Step("4가지 데이터 영역 (이 튜토리얼의 가상 온실 기준)");
        ConsoleUi.Table(
            ["영역", "크기", "접근", "온실의 예"],
            ["Coil", "1비트", "읽기/쓰기", "환기팬, 급수펌프, 조명"],
            ["Discrete Input", "1비트", "읽기 전용", "출입문 열림, 물탱크 부족"],
            ["Input Register", "16비트", "읽기 전용", "현재 온도, 현재 습도"],
            ["Holding Register", "16비트", "읽기/쓰기", "목표 온도, 목표 습도, 보정 계수"]);

        ConsoleUi.Step("Function Code");
        ConsoleUi.Table(
            ["FC", "이름", "대상 영역", "동작"],
            ["01", "Read Coils", "Coil", "여러 개 읽기"],
            ["02", "Read Discrete Inputs", "Discrete Input", "여러 개 읽기"],
            ["03", "Read Holding Registers", "Holding Register", "여러 개 읽기"],
            ["04", "Read Input Registers", "Input Register", "여러 개 읽기"],
            ["05", "Write Single Coil", "Coil", "1개 쓰기"],
            ["06", "Write Single Register", "Holding Register", "1개 쓰기"],
            ["15", "Write Multiple Coils", "Coil", "여러 개 쓰기"],
            ["16", "Write Multiple Registers", "Holding Register", "여러 개 쓰기"]);

        ConsoleUi.Step("주소 표기에 주의");
        ConsoleUi.Lines(
            "프레임에는 0부터 시작하는 프로토콜 주소가 들어갑니다. 이 튜토리얼도 0부터 셉니다.",
            "장비 매뉴얼의 40001은 보통 Holding Register의 프로토콜 주소 0을 뜻합니다.");

        ConsoleUi.Step("Modbus TCP와 RTU의 차이");
        ConsoleUi.Table(
            ["항목", "Modbus TCP", "Modbus RTU"],
            ["통신 매체", "이더넷 (TCP 502번 포트)", "시리얼 (RS-485, RS-232)"],
            ["MBAP 헤더", "있음 (7바이트)", "없음"],
            ["CRC", "없음 (TCP가 오류를 검사)", "있음 (프레임 끝 2바이트)"],
            ["Unit ID", "MBAP 헤더의 마지막 바이트", "프레임의 첫 바이트"],
            ["장비 구분", "주로 IP 주소", "Unit ID (한 선에 여러 장비 연결)"],
            ["PDU", "같음 (FC + 데이터)", "같음 (FC + 데이터)"]);

        ConsoleUi.Section("정리");
        ConsoleUi.Lines(
            "Master가 묻고 Slave가 답한다.",
            "영역은 '1비트인가 16비트인가', '쓸 수 있는가'의 조합으로 4가지다.",
            "TCP와 RTU는 겉포장만 다르고 알맹이(PDU)는 같다.");

        ConsoleUi.Section("직접 해보기");
        ConsoleUi.Lines(
            "Lessons/Lesson01.cs의 Function Code 표에 '레지스터 1개를 읽을 때는?'이라는 행을 추가하고",
            "어떤 FC를 써야 하는지 채워 보십시오. (힌트: 읽기에는 '1개 전용' FC가 없습니다.)");

        return Task.CompletedTask;
    }
}

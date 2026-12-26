using System.Net.Sockets;
using ModbusTutorial.Common;
using NModbus;

namespace ModbusTutorial.Lessons;

public sealed class Lesson03 : ILesson
{
    public int Number => 3;

    public string Title => "NModbus로 읽기";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        ConsoleUi.Section("학습 목표");
        ConsoleUi.Lines("NModbus로 4가지 영역(FC 01, 02, 03, 04)을 읽고 단위를 붙여 출력할 수 있다.");

        ConsoleUi.Section("개념 설명");
        ConsoleUi.Lines(
            "Lesson 2에서 직접 한 프레임 생성, 수신, 검사를 NModbus가 대신합니다.",
            "사용 순서: TcpClient 연결 -> CreateMaster -> 타임아웃 설정 -> 읽기 메서드 호출",
            "- FC 01 ReadCoilsAsync            : bool[]",
            "- FC 02 ReadInputsAsync           : bool[]   (Discrete Input)",
            "- FC 03 ReadHoldingRegistersAsync : ushort[]",
            "- FC 04 ReadInputRegistersAsync   : ushort[]",
            "인자는 모두 (Unit ID, 시작 주소, 개수)입니다.",
            "레지스터에는 단위 정보가 없으므로 '0.1°C 단위' 같은 규칙은 매뉴얼을 보고 적용합니다.");

        ConsoleUi.Section("실행");

        // 1. TCP 연결. using으로 선언하면 예외가 나도 소켓이 반드시 닫힌다.
        using var client = new TcpClient();
        await client.ConnectAsync(ModbusSettings.IpAddress, ModbusSettings.Port, cancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromMilliseconds(ModbusSettings.ConnectTimeoutMs), cancellationToken);

        // 2. 연결된 TcpClient로 Master를 만든다. NModbus의 기본 응답 대기 시간은 무제한이므로 꼭 지정한다.
        using IModbusMaster master = new ModbusFactory().CreateMaster(client);
        master.Transport.ReadTimeout = ModbusSettings.ResponseTimeoutMs;
        master.Transport.WriteTimeout = ModbusSettings.ResponseTimeoutMs;
        master.Transport.Retries = ModbusSettings.Retries;

        // 3. 읽기. NModbus의 Async 메서드는 CancellationToken을 받지 않는다.
        //    WaitAsync를 붙이면 Ctrl+C를 눌렀을 때 응답을 기다리지 않고 빠져나올 수 있다.
        ConsoleUi.Step($"FC 01 Read Coils (주소 0, 개수 {ModbusSettings.Coils.Count})");
        bool[] coils = await master.ReadCoilsAsync(
            ModbusSettings.UnitId, 0, ModbusSettings.Coils.Count).WaitAsync(cancellationToken);
        ConsoleUi.Table(
            ["주소", "이름", "받은 값", "의미"],
            ["0", "환기팬", $"{coils[ModbusSettings.Coils.Fan]}", OnOff(coils[ModbusSettings.Coils.Fan])],
            ["1", "급수펌프", $"{coils[ModbusSettings.Coils.Pump]}", OnOff(coils[ModbusSettings.Coils.Pump])],
            ["2", "조명", $"{coils[ModbusSettings.Coils.Light]}", OnOff(coils[ModbusSettings.Coils.Light])]);

        ConsoleUi.Step($"FC 02 Read Discrete Inputs (주소 0, 개수 {ModbusSettings.DiscreteInputs.Count})");
        bool[] inputs = await master.ReadInputsAsync(
            ModbusSettings.UnitId, 0, ModbusSettings.DiscreteInputs.Count).WaitAsync(cancellationToken);
        bool doorOpen = inputs[ModbusSettings.DiscreteInputs.DoorOpen];
        bool tankLow = inputs[ModbusSettings.DiscreteInputs.TankLow];
        ConsoleUi.Table(
            ["주소", "이름", "받은 값", "의미"],
            ["0", "출입문 열림", $"{doorOpen}", doorOpen ? "열림" : "닫힘"],
            ["1", "물탱크 부족", $"{tankLow}", tankLow ? "물 부족" : "정상"]);

        ConsoleUi.Step($"FC 04 Read Input Registers (주소 0, 개수 {ModbusSettings.InputRegisters.Count})");
        ushort[] measured = await master.ReadInputRegistersAsync(
            ModbusSettings.UnitId, 0, ModbusSettings.InputRegisters.Count).WaitAsync(cancellationToken);
        ushort temperature = measured[ModbusSettings.InputRegisters.Temperature];
        ushort humidity = measured[ModbusSettings.InputRegisters.Humidity];
        ConsoleUi.Table(
            ["주소", "이름", "받은 값", "의미"],
            ["0", "현재 온도", $"{temperature}", $"{RegisterConverter.ToTemperature(temperature):F1}°C"],
            ["1", "현재 습도", $"{humidity}", $"{RegisterConverter.ToHumidity(humidity):F1}%"]);

        ConsoleUi.Step($"FC 03 Read Holding Registers (주소 0, 개수 {ModbusSettings.HoldingRegisters.Count})");
        ushort[] holding = await master.ReadHoldingRegistersAsync(
            ModbusSettings.UnitId, 0, ModbusSettings.HoldingRegisters.Count).WaitAsync(cancellationToken);
        ushort targetTemperature = holding[ModbusSettings.HoldingRegisters.TargetTemperature];
        ushort targetHumidity = holding[ModbusSettings.HoldingRegisters.TargetHumidity];
        ushort highWord = holding[ModbusSettings.HoldingRegisters.Calibration];
        ushort lowWord = holding[ModbusSettings.HoldingRegisters.Calibration + 1];
        ConsoleUi.Table(
            ["주소", "이름", "받은 값", "의미"],
            ["0", "목표 온도", $"{targetTemperature}", $"{RegisterConverter.ToTemperature(targetTemperature):F1}°C"],
            ["1", "목표 습도", $"{targetHumidity}", $"{RegisterConverter.ToHumidity(targetHumidity):F1}%"],
            ["2~3", "보정 계수", $"0x{highWord:X4} 0x{lowWord:X4}", $"{RegisterConverter.ToFloat(highWord, lowWord)}"]);

        ConsoleUi.Section("정리");
        ConsoleUi.Lines(
            "영역마다 메서드가 다르고, 주소 0번은 영역마다 따로 있다.",
            "연속된 주소는 한 번에 읽는 것이 여러 번 나눠 읽는 것보다 빠르다.",
            "NModbus는 ushort[]까지만 돌려준다. 부호와 단위는 직접 처리해야 한다.");

        ConsoleUi.Section("직접 해보기");
        ConsoleUi.Lines(
            "Lessons/Lesson03.cs에 '현재 습도'만 읽는 코드를 추가하십시오. (시작 주소 1, 개수 1)",
            "이때 결과 배열에서 습도는 몇 번째 요소입니까?");
    }

    private static string OnOff(bool value) => value ? "켜짐" : "꺼짐";
}

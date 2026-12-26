using System.Net.Sockets;
using ModbusTutorial.Common;
using NModbus;

namespace ModbusTutorial.Lessons;

public sealed class Lesson05 : ILesson
{
    public int Number => 5;

    public string Title => "데이터 형식 변환";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        ConsoleUi.Section("학습 목표");
        ConsoleUi.Lines("음수, 배율, float32를 레지스터 값과 서로 변환하고, 워드 순서 오류를 알아볼 수 있다.");

        ConsoleUi.Section("개념 설명");
        ConsoleUi.Lines(
            "레지스터는 부호 없는 16비트(0~65535)입니다. 음수나 소수는 약속을 정해 담습니다.",
            "- 음수  : 같은 비트를 int16으로 해석합니다(2의 보수). 0xFFCE = 65486 = -50",
            "- 소수  : 10을 곱해 정수로 보내고 받은 쪽에서 10으로 나눕니다. 23.5°C -> 235",
            "- float32: 32비트이므로 레지스터 2개에 나눠 담습니다.",
            "레지스터 안의 바이트 순서는 규격(빅엔디언)으로 정해져 있지만,",
            "레지스터 2개 중 어느 쪽이 상위 워드인지는 규격에 없어 장비마다 다릅니다.");

        ConsoleUi.Section("실행");
        ConsoleUi.Step("음수 온도: -5.0°C -> 레지스터 -> °C");
        const double celsius = -5.0;
        ushort register = RegisterConverter.FromTemperature(celsius);
        ConsoleUi.Table(
            ["단계", "값"],
            ["원래 온도", $"{celsius:F1}°C"],
            ["10을 곱한 int16", $"{RegisterConverter.ToInt16(register)}"],
            ["레지스터 값", $"0x{register:X4} (ushort로 보면 {register})"],
            ["올바른 해석 (int16)", $"{RegisterConverter.ToTemperature(register):F1}°C"],
            ["잘못된 해석 (ushort)", $"{register / 10.0:F1}°C"]);

        using var client = new TcpClient();
        await client.ConnectAsync(ModbusSettings.IpAddress, ModbusSettings.Port, cancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromMilliseconds(ModbusSettings.ConnectTimeoutMs), cancellationToken);

        using IModbusMaster master = new ModbusFactory().CreateMaster(client);
        master.Transport.ReadTimeout = ModbusSettings.ResponseTimeoutMs;
        master.Transport.WriteTimeout = ModbusSettings.ResponseTimeoutMs;
        master.Transport.Retries = ModbusSettings.Retries;

        const byte unitId = ModbusSettings.UnitId;
        const ushort targetAddress = ModbusSettings.HoldingRegisters.TargetTemperature;
        const ushort calibrationAddress = ModbusSettings.HoldingRegisters.Calibration;

        // 실습이 끝나면 되돌리기 위해 현재 값을 기억해 둔다.
        ushort[] original = await master.ReadHoldingRegistersAsync(
            unitId, 0, ModbusSettings.HoldingRegisters.Count).WaitAsync(cancellationToken);

        ConsoleUi.Step("Slave의 목표 온도에 -5.0°C를 쓰고 다시 읽기");
        await master.WriteSingleRegisterAsync(unitId, targetAddress, register).WaitAsync(cancellationToken);
        ushort[] readBack = await master.ReadHoldingRegistersAsync(
            unitId, targetAddress, 1).WaitAsync(cancellationToken);
        ConsoleUi.Lines(
            $"쓴 값: 0x{register:X4}, 읽은 값: 0x{readBack[0]:X4} -> {RegisterConverter.ToTemperature(readBack[0]):F1}°C");

        ConsoleUi.Step("float32: 보정 계수에 23.5를 쓰고 레지스터 2개로 읽기");
        ushort[] words = RegisterConverter.FromFloat(23.5f);
        await master.WriteMultipleRegistersAsync(unitId, calibrationAddress, words).WaitAsync(cancellationToken);
        ushort[] received = await master.ReadHoldingRegistersAsync(
            unitId, calibrationAddress, 2).WaitAsync(cancellationToken);
        ConsoleUi.Lines(
            $"Register 2 = 0x{received[0]:X4} (상위 워드), Register 3 = 0x{received[1]:X4} (하위 워드)");

        // 두 해석은 같은 레지스터를 쓰고 합치는 순서만 다르다. 순서가 틀려도 예외는 나지 않는다.
        float correct = RegisterConverter.ToFloat(highWord: received[0], lowWord: received[1]);
        float swapped = RegisterConverter.ToFloat(highWord: received[1], lowWord: received[0]);
        Console.WriteLine();
        ConsoleUi.Table(
            ["워드 순서", "합친 32비트", "float32 값"],
            ["상위 워드 먼저 (올바름)", $"0x{received[0]:X4}{received[1]:X4}", $"{correct}"],
            ["하위 워드 먼저 (잘못됨)", $"0x{received[1]:X4}{received[0]:X4}", $"{swapped}"]);

        ConsoleUi.Step("실습 전 값으로 되돌리기");
        await master.WriteMultipleRegistersAsync(unitId, 0, original).WaitAsync(cancellationToken);
        ConsoleUi.Lines("Holding Register 4개를 되돌렸습니다.");

        ConsoleUi.Section("정리");
        ConsoleUi.Lines(
            "형식이 틀려도 통신은 성공한다. 오류 대신 이상한 값이 나온다.",
            "영하에서 온도가 6500°C 근처로 보이면 int16 변환을 빠뜨린 것이다.",
            "float 값이 0에 아주 가깝거나 터무니없이 크면 워드 순서를 의심한다.");

        ConsoleUi.Section("직접 해보기");
        ConsoleUi.Lines(
            "Common/RegisterConverter.cs에 int32를 레지스터 2개로 나누고 합치는 메서드를 추가하십시오.",
            "-100000을 변환했다가 되돌려서 같은 값이 나오는지 확인하십시오.");
    }
}

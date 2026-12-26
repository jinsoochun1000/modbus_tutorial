using System.Net.Sockets;
using ModbusTutorial.Common;
using NModbus;

namespace ModbusTutorial.Lessons;

public sealed class Lesson04 : ILesson
{
    public int Number => 4;

    public string Title => "NModbus로 쓰기";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        ConsoleUi.Section("학습 목표");
        ConsoleUi.Lines("FC 05, 06, 15, 16으로 값을 쓰고, 다시 읽어서 실제로 바뀌었는지 확인할 수 있다.");

        ConsoleUi.Section("개념 설명");
        ConsoleUi.Lines(
            "쓸 수 있는 영역은 Coil과 Holding Register뿐입니다.",
            "- FC 05 WriteSingleCoilAsync        : Coil 1개",
            "- FC 06 WriteSingleRegisterAsync    : Holding Register 1개",
            "- FC 15 WriteMultipleCoilsAsync     : 연속된 Coil 여러 개",
            "- FC 16 WriteMultipleRegistersAsync : 연속된 Holding Register 여러 개",
            "쓰기 응답은 'Slave가 요청을 받아들였다'는 뜻입니다. 장비가 값을 제한하거나",
            "다른 Master가 바꿀 수도 있으므로 중요한 값은 다시 읽어 확인합니다.",
            "float32처럼 레지스터 2개를 쓰는 값은 FC 16으로 한 번에 써야 합니다.",
            "FC 06으로 나눠 쓰면 그 사이에 반쪽만 바뀐 값이 읽힐 수 있습니다.");

        ConsoleUi.Section("실행");
        using var client = new TcpClient();
        await client.ConnectAsync(ModbusSettings.IpAddress, ModbusSettings.Port, cancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromMilliseconds(ModbusSettings.ConnectTimeoutMs), cancellationToken);

        using IModbusMaster master = new ModbusFactory().CreateMaster(client);
        master.Transport.ReadTimeout = ModbusSettings.ResponseTimeoutMs;
        master.Transport.WriteTimeout = ModbusSettings.ResponseTimeoutMs;
        master.Transport.Retries = ModbusSettings.Retries;

        const byte unitId = ModbusSettings.UnitId;

        // 다른 Lesson에 영향을 주지 않도록 현재 값을 기억해 두었다가 마지막에 되돌린다.
        bool[] originalCoils = await master.ReadCoilsAsync(
            unitId, 0, ModbusSettings.Coils.Count).WaitAsync(cancellationToken);
        ushort[] originalRegisters = await master.ReadHoldingRegistersAsync(
            unitId, 0, ModbusSettings.HoldingRegisters.Count).WaitAsync(cancellationToken);

        ConsoleUi.Step("FC 05 Write Single Coil: 환기팬을 반대 상태로 바꾸기");
        bool newFan = !originalCoils[ModbusSettings.Coils.Fan];
        await master.WriteSingleCoilAsync(unitId, ModbusSettings.Coils.Fan, newFan).WaitAsync(cancellationToken);
        bool[] fan = await master.ReadCoilsAsync(unitId, ModbusSettings.Coils.Fan, 1).WaitAsync(cancellationToken);
        PrintResult($"{originalCoils[ModbusSettings.Coils.Fan]}", $"{newFan}", $"{fan[0]}");

        ConsoleUi.Step("FC 06 Write Single Register: 목표 온도를 27.5°C로 바꾸기");
        ushort newTemperature = RegisterConverter.FromTemperature(27.5);
        await master.WriteSingleRegisterAsync(
            unitId, ModbusSettings.HoldingRegisters.TargetTemperature, newTemperature).WaitAsync(cancellationToken);
        ushort[] temperature = await master.ReadHoldingRegistersAsync(
            unitId, ModbusSettings.HoldingRegisters.TargetTemperature, 1).WaitAsync(cancellationToken);
        PrintResult(
            $"{originalRegisters[ModbusSettings.HoldingRegisters.TargetTemperature]}",
            $"{newTemperature}",
            $"{temperature[0]}");

        ConsoleUi.Step("FC 15 Write Multiple Coils: 환기팬, 급수펌프, 조명을 한 번에 바꾸기");
        bool[] newCoils = [true, true, false];
        await master.WriteMultipleCoilsAsync(unitId, 0, newCoils).WaitAsync(cancellationToken);
        bool[] coils = await master.ReadCoilsAsync(
            unitId, 0, ModbusSettings.Coils.Count).WaitAsync(cancellationToken);
        // 환기팬은 바로 위의 FC 05에서 이미 바뀌었으므로 "이전" 값도 그때 읽은 값을 쓴다.
        PrintResult(
            string.Join(", ", fan[0], originalCoils[1], originalCoils[2]),
            string.Join(", ", newCoils),
            string.Join(", ", coils));

        ConsoleUi.Step("FC 16 Write Multiple Registers: 보정 계수(float32)를 1.25로 바꾸기");
        ushort[] newCalibration = RegisterConverter.FromFloat(1.25f);
        await master.WriteMultipleRegistersAsync(
            unitId, ModbusSettings.HoldingRegisters.Calibration, newCalibration).WaitAsync(cancellationToken);
        ushort[] calibration = await master.ReadHoldingRegistersAsync(
            unitId, ModbusSettings.HoldingRegisters.Calibration, 2).WaitAsync(cancellationToken);
        PrintResult(
            DescribeFloat(originalRegisters[ModbusSettings.HoldingRegisters.Calibration..]),
            DescribeFloat(newCalibration),
            DescribeFloat(calibration));

        ConsoleUi.Step("실습 전 값으로 되돌리기 (FC 15, FC 16)");
        await master.WriteMultipleCoilsAsync(unitId, 0, originalCoils).WaitAsync(cancellationToken);
        await master.WriteMultipleRegistersAsync(unitId, 0, originalRegisters).WaitAsync(cancellationToken);
        ConsoleUi.Lines("Coil 3개와 Holding Register 4개를 되돌렸습니다.");

        ConsoleUi.Section("정리");
        ConsoleUi.Lines(
            "1개는 FC 05/06, 여러 개는 FC 15/16을 쓴다.",
            "레지스터 2개짜리 값은 FC 16으로 한 번에 쓴다.",
            "쓰기가 성공해도 중요한 값은 다시 읽어 확인한다.");

        ConsoleUi.Section("직접 해보기");
        ConsoleUi.Lines(
            "Lessons/Lesson04.cs에서 목표 온도와 목표 습도(70.0%)를 FC 16 한 번으로 쓰도록 바꾸십시오.",
            "'되돌리기' 단계를 지우고 Lesson 3을 실행하면 바뀐 값이 남아 있는지도 확인해 보십시오.");
    }

    private static void PrintResult(string before, string written, string readBack)
    {
        ConsoleUi.Table(
            ["이전 값", "쓴 값", "다시 읽은 값", "확인"],
            [before, written, readBack, written == readBack ? "일치" : "불일치"]);
    }

    private static string DescribeFloat(ushort[] words) =>
        $"{RegisterConverter.ToFloat(words[0], words[1])} (0x{words[0]:X4} 0x{words[1]:X4})";
}

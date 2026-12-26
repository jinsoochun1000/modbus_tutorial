using System.Diagnostics;
using System.Net.Sockets;
using ModbusTutorial.Common;
using NModbus;

namespace ModbusTutorial.Lessons;

public sealed class Lesson06 : ILesson
{
    public int Number => 6;

    public string Title => "오류 처리";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        ConsoleUi.Section("학습 목표");
        ConsoleUi.Lines("예외 응답, 타임아웃, 연결 실패를 구분하고 각각 알맞게 처리할 수 있다.");

        ConsoleUi.Section("개념 설명");
        ConsoleUi.Lines(
            "Modbus 통신은 크게 세 단계에서 실패하며, 단계마다 원인과 대처가 다릅니다.",
            "- 연결 실패: TCP 연결부터 안 됨. IP, 포트, Slave 실행 여부를 확인합니다.",
            "- 타임아웃 : 연결은 됐지만 응답이 없음. Unit ID나 장비 상태를 확인합니다.",
            "- 예외 응답: Slave가 요청을 이해했지만 거절함. 주소나 값을 고쳐야 합니다.",
            "예외 응답은 같은 요청을 다시 보내도 결과가 같습니다. (처리 중과 바쁨을 뜻하는 05, 06 제외)",
            "반대로 타임아웃은 일시적일 수 있어 재시도가 도움이 되기도 합니다.",
            "이 튜토리얼은 대기 시간을 예측할 수 있도록 재시도를 0회로 정했습니다.");

        ConsoleUi.Section("실행");
        await ReadMissingAddressAsync(cancellationToken);
        await ReadMissingUnitAsync(cancellationToken);
        await ConnectClosedPortAsync(cancellationToken);

        ConsoleUi.Section("정리");
        ConsoleUi.Lines(
            "SlaveException = 예외 응답, IOException(TimedOut) = 타임아웃, SocketException = 연결 실패",
            "타임아웃이 나면 늦은 응답이 섞일 수 있으므로 연결을 닫고 새로 연결하는 것이 안전하다.",
            "NModbus는 기본값이 무제한 대기, 재시도 3회이므로 두 값을 항상 직접 정한다.");

        ConsoleUi.Section("직접 해보기");
        ConsoleUi.Lines(
            "ModbusSettings.cs의 Retries를 2로 바꾸고 이 Lesson을 다시 실행하십시오.",
            "2번 실습의 경과 시간이 몇 초로 늘어납니까? (힌트: 재시도 사이에 0.25초씩 쉽니다.)");
    }

    private static async Task ReadMissingAddressAsync(CancellationToken cancellationToken)
    {
        ConsoleUi.Step($"1. 없는 주소 읽기: Holding Register {ModbusSettings.MissingAddress}번");
        using TcpClient client = await ConnectAsync(ModbusSettings.Port, cancellationToken);
        using IModbusMaster master = CreateMaster(client);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            await master.ReadHoldingRegistersAsync(
                ModbusSettings.UnitId, ModbusSettings.MissingAddress, 1).WaitAsync(cancellationToken);
            ConsoleUi.Lines("예상과 달리 성공했습니다. Slave의 메모리 맵을 확인하십시오.");
        }
        catch (SlaveException exception)
        {
            // 응답이 정상적으로 왔기 때문에 연결은 멀쩡하다. 같은 연결로 다음 요청을 보내도 된다.
            string meaning = exception.SlaveExceptionCode == SlaveExceptionCodes.IllegalDataAddress
                ? "Illegal Data Address"
                : "그 밖의 예외";
            PrintElapsed(stopwatch);
            ConsoleUi.Error(
                $"예외 응답: 코드 {exception.SlaveExceptionCode:X2} ({meaning})",
                "Slave가 응답했지만 요청한 주소가 메모리 맵에 없습니다.",
                "매뉴얼에서 주소와 개수를 확인하십시오. 1부터 세는 주소가 아닌지도 확인하십시오.");
        }
    }

    private static async Task ReadMissingUnitAsync(CancellationToken cancellationToken)
    {
        ConsoleUi.Step($"2. 없는 Unit ID {ModbusSettings.MissingUnitId}에 요청하기 " +
            $"(약 {ModbusSettings.ResponseTimeoutMs / 1000.0:F0}초 대기)");
        using TcpClient client = await ConnectAsync(ModbusSettings.Port, cancellationToken);
        using IModbusMaster master = CreateMaster(client);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            await master.ReadHoldingRegistersAsync(
                ModbusSettings.MissingUnitId, 0, 1).WaitAsync(cancellationToken);
            ConsoleUi.Lines("예상과 달리 성공했습니다. Slave의 Unit ID를 확인하십시오.");
        }
        catch (IOException exception) when (exception.InnerException
            is SocketException { SocketErrorCode: SocketError.TimedOut })
        {
            // NModbus는 소켓의 수신 타임아웃을 IOException으로 감싸서 던진다.
            // 안쪽 SocketException까지 봐야 "응답 없음"과 "연결 끊김"을 구분할 수 있다.
            PrintElapsed(stopwatch);
            ConsoleUi.Error(
                "타임아웃: 연결은 됐지만 응답이 없습니다.",
                $"Unit ID {ModbusSettings.MissingUnitId}번 Slave가 없어서 아무도 응답하지 않았습니다.",
                "Unit ID, 장비 전원, 게이트웨이 뒤쪽 배선을 확인하십시오.");
        }
    }

    private static async Task ConnectClosedPortAsync(CancellationToken cancellationToken)
    {
        ConsoleUi.Step($"3. 닫힌 포트 {ModbusSettings.ClosedPort}에 연결하기 (몇 초 걸릴 수 있음)");

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using TcpClient client = await ConnectAsync(ModbusSettings.ClosedPort, cancellationToken);
            ConsoleUi.Lines(
                $"예상과 달리 연결됐습니다. 다른 프로그램이 {ModbusSettings.ClosedPort} 포트를 쓰고 있습니다.",
                "ModbusSettings.cs의 ClosedPort를 쓰지 않는 번호로 바꾸십시오.");
        }
        catch (SocketException exception) when (exception.SocketErrorCode == SocketError.ConnectionRefused)
        {
            // Modbus 요청은 보내지도 못했다. 따라서 Unit ID나 주소는 원인이 아니다.
            PrintElapsed(stopwatch);
            ConsoleUi.Error(
                "연결 실패: 상대가 TCP 연결을 거부했습니다.",
                $"{ModbusSettings.ClosedPort} 포트에서 기다리는 프로그램이 없습니다.",
                "Slave가 실행 중인지, IP와 포트 번호가 맞는지 확인하십시오.");
        }
    }

    // 타임아웃이 난 연결은 다시 쓰지 않도록 실습마다 새로 연결한다.
    private static async Task<TcpClient> ConnectAsync(int port, CancellationToken cancellationToken)
    {
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(ModbusSettings.IpAddress, port, cancellationToken).AsTask()
                .WaitAsync(TimeSpan.FromMilliseconds(ModbusSettings.ConnectTimeoutMs), cancellationToken);
            return client;
        }
        catch
        {
            // 연결에 실패하면 호출한 쪽은 client를 받지 못해 해제할 수 없으므로 여기서 해제한다.
            client.Dispose();
            throw;
        }
    }

    private static IModbusMaster CreateMaster(TcpClient client)
    {
        IModbusMaster master = new ModbusFactory().CreateMaster(client);
        master.Transport.ReadTimeout = ModbusSettings.ResponseTimeoutMs;
        master.Transport.WriteTimeout = ModbusSettings.ResponseTimeoutMs;
        master.Transport.Retries = ModbusSettings.Retries;
        return master;
    }

    private static void PrintElapsed(Stopwatch stopwatch) =>
        ConsoleUi.Lines($"경과 시간: {stopwatch.Elapsed.TotalSeconds:F1}초");
}

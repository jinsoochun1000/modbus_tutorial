using System.Net.Sockets;
using System.Text;
using ModbusTutorial;
using ModbusTutorial.Common;
using ModbusTutorial.Lessons;
using ModbusTutorial.Slave;

// Windows 콘솔의 기본 코드 페이지에서는 한글이 깨질 수 있으므로 가장 먼저 UTF-8로 바꾼다.
Console.OutputEncoding = Encoding.UTF8;

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    // 기본 동작은 프로세스 즉시 종료다. 이를 막고 취소 신호만 보내야
    // 소켓과 타이머를 정리한 뒤 끝낼 수 있다.
    e.Cancel = true;
    shutdown.Cancel();
};

string mode = args.Length == 0 ? "all" : args[0].ToLowerInvariant();
try
{
    switch (mode)
    {
        case "all":
            await using (GreenhouseSlave slave = GreenhouseSlave.Start())
            {
                await RunMenuAsync("Slave 내장", shutdown.Token);
            }

            return 0;

        case "server":
            await using (GreenhouseSlave slave = GreenhouseSlave.Start())
            {
                await RunServerAsync(slave, shutdown.Token);
            }

            return 0;

        case "client":
            await RunMenuAsync("client 모드", shutdown.Token);
            return 0;

        default:
            Console.WriteLine($"알 수 없는 인자입니다: {args[0]}");
            Console.WriteLine("사용법: dotnet run | dotnet run -- server | dotnet run -- client");
            return 2;
    }
}
catch (SocketException exception) when (exception.SocketErrorCode
    is SocketError.AddressAlreadyInUse or SocketError.AccessDenied)
{
    // Windows가 예약해 둔 포트를 열면 "사용 중"이 아니라 "권한 없음"(AccessDenied)으로 실패한다.
    ConsoleUi.Error($"{ModbusSettings.Port} 포트를 열 수 없습니다. ({exception.SocketErrorCode})",
        "이 튜토리얼이 이미 실행 중이거나, 다른 프로그램 또는 Windows가 이 포트를 쓰고 있습니다.",
        "아래 방법 중 하나를 사용하십시오.");
    ConsoleUi.Lines(
        "1) 'dotnet run -- server'가 이미 실행 중이면 여기서는 'dotnet run -- client'를 실행합니다.",
        $"2) 'netstat -ano | findstr :{ModbusSettings.Port}'의 마지막 열(PID)로 프로그램을 찾아 종료합니다.",
        "3) 찾는 프로그램이 없으면 'netsh int ipv4 show excludedportrange tcp'로 예약된 포트인지 확인합니다.",
        "4) ModbusSettings.cs의 Port를 다른 값으로 바꿉니다.");
    return 1;
}
catch (Exception exception)
{
    ConsoleUi.CommunicationError(exception);
    return 1;
}

static async Task RunServerAsync(GreenhouseSlave slave, CancellationToken cancellationToken)
{
    ConsoleUi.Title("가상 온실 제어기 (Modbus TCP Slave)");
    ConsoleUi.Lines(
        $"주소: {ModbusSettings.IpAddress}:{ModbusSettings.Port}, Unit ID: {ModbusSettings.UnitId}",
        "다른 터미널에서 'dotnet run -- client'를 실행하십시오.",
        "종료하려면 Ctrl+C를 누르십시오.");

    try
    {
        await slave.Completion.WaitAsync(cancellationToken);
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        Console.WriteLine();
        Console.WriteLine("Slave를 종료합니다.");
    }
}

static async Task RunMenuAsync(string modeName, CancellationToken cancellationToken)
{
    ILesson[] lessons =
    [
        new Lesson01(),
        new Lesson02(),
        new Lesson03(),
        new Lesson04(),
        new Lesson05(),
        new Lesson06(),
        new Lesson07()
    ];

    while (!cancellationToken.IsCancellationRequested)
    {
        ConsoleUi.Title($"Modbus TCP 튜토리얼 ({modeName})");
        foreach (ILesson lesson in lessons)
        {
            Console.WriteLine($"  {lesson.Number}. {lesson.Title}");
        }

        Console.WriteLine("  0. 종료");
        Console.WriteLine();
        Console.Write("번호를 입력하십시오: ");

        // Ctrl+C를 누르거나 입력이 끝나면 null이 온다. 메뉴를 무한히 다시 그리지 않도록 끝낸다.
        string? input = await ReadLineAsync(cancellationToken);
        if (input is null || input.Trim() == "0")
        {
            return;
        }

        ILesson? selected = lessons.FirstOrDefault(lesson => lesson.Number.ToString() == input.Trim());
        if (selected is null)
        {
            Console.WriteLine("메뉴에 있는 번호를 입력하십시오.");
            continue;
        }

        ConsoleUi.Title($"Lesson {selected.Number}. {selected.Title}");
        try
        {
            await selected.RunAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Console.WriteLine();
            Console.WriteLine("Ctrl+C를 눌러 Lesson을 중단했습니다.");
            return;
        }
        catch (Exception exception)
        {
            // Lesson 하나가 실패해도 프로그램은 끝내지 않고 원인을 알려 준 뒤 메뉴로 돌아간다.
            ConsoleUi.CommunicationError(exception);
        }

        Console.WriteLine();
        Console.Write("Enter 키를 누르면 메뉴로 돌아갑니다. ");
        await ReadLineAsync(cancellationToken);
    }
}

static async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
{
    try
    {
        // Console.ReadLine은 취소할 수 없어서 Ctrl+C를 눌러도 Enter를 기다리며 멈춰 있을 수 있다.
        // 별도 스레드에서 기다리게 하고, 취소되면 입력을 포기하고 빠져나온다.
        return await Task.Run(Console.ReadLine, cancellationToken).WaitAsync(cancellationToken);
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        Console.WriteLine();
        return null;
    }
}

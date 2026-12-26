using System.Net.Sockets;
using ModbusTutorial.Client.Services;
using NModbus;

namespace ModbusTutorial.Client.UI;

/// <summary>
/// 사용자가 콘솔에서 Modbus TCP 기능을 실습할 수 있도록 메뉴, 입력 파싱, 결과 출력,
/// 그리고 친절한 한글 예외 안내를 담당하는 UI 클래스입니다.
/// </summary>
public sealed class ConsoleMenu
{
    private readonly ModbusClientService _client;

    /// <summary>
    /// <see cref="ConsoleMenu"/>를 초기화합니다.
    /// </summary>
    /// <param name="client">통신을 수행할 <see cref="ModbusClientService"/> 인스턴스</param>
    public ConsoleMenu(ModbusClientService client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <summary>
    /// 사용자가 종료(0)를 선택할 때까지 무한 루프로 콘솔 메뉴를 실행합니다.
    /// </summary>
    public async Task RunAsync()
    {
        PrintWelcomeBanner();

        // 최초 1회 연결 시도 (실패해도 프로그램이 종료되지 않고 이후 메뉴 실행 시 자동 재연결)
        await ExecuteSafelyAsync(async () =>
        {
            await _client.EnsureConnectedAsync();
            WriteColored($"[연결 성공] {_client.Options.ServerIp}:{_client.Options.ServerPort} (Slave ID: {_client.Options.SlaveId})", ConsoleColor.Green);
        });

        while (true)
        {
            PrintMenu();
            Console.Write("메뉴 번호 선택 > ");
            var choice = Console.ReadLine()?.Trim();

            switch (choice)
            {
                case "1":
                    await HandleReadCoilsAsync();
                    break;
                case "2":
                    await HandleReadDiscreteInputsAsync();
                    break;
                case "3":
                    await HandleReadHoldingRegistersAsync();
                    break;
                case "4":
                    await HandleReadInputRegistersAsync();
                    break;
                case "5":
                    await HandleWriteSingleCoilAsync();
                    break;
                case "6":
                    await HandleWriteSingleRegisterAsync();
                    break;
                case "7":
                    await HandleWriteMultipleRegistersAsync();
                    break;
                case "8":
                    await HandleAutoPollingAsync();
                    break;
                case "0":
                    Console.WriteLine("프로그램을 종료합니다. 감사합니다.");
                    return;
                default:
                    WriteColored("[안내] 0 ~ 8 사이의 메뉴 번호를 입력해 주세요.", ConsoleColor.Yellow);
                    break;
            }
        }
    }

    private async Task HandleReadCoilsAsync()
    {
        Console.WriteLine("\n--- [1] Read Coils (FC 01 / 0x 출력 접점 읽기) ---");
        if (!TryReadUShort("시작 주소 (0-based, 예: 0): ", out var address) ||
            !TryReadCount("읽을 개수 (예: 4): ", out var count))
        {
            return;
        }

        await ExecuteSafelyAsync(async () =>
        {
            var values = await _client.ReadCoilsAsync(address, count);
            Console.WriteLine("[결과] Coils 상태:");
            for (var i = 0; i < values.Length; i++)
            {
                var status = values[i] ? "ON (1)" : "OFF (0)";
                Console.WriteLine($"  주소 {address + i} (0x{address + i:X4} / 1-based {address + i + 1:D5}) : {status}");
            }
        });
    }

    private async Task HandleReadDiscreteInputsAsync()
    {
        Console.WriteLine("\n--- [2] Read Discrete Inputs (FC 02 / 1x 입력 접점 읽기) ---");
        if (!TryReadUShort("시작 주소 (0-based, 예: 0): ", out var address) ||
            !TryReadCount("읽을 개수 (예: 3): ", out var count))
        {
            return;
        }

        await ExecuteSafelyAsync(async () =>
        {
            var values = await _client.ReadDiscreteInputsAsync(address, count);
            Console.WriteLine("[결과] Discrete Inputs 상태:");
            for (var i = 0; i < values.Length; i++)
            {
                var status = values[i] ? "ON (1)" : "OFF (0)";
                Console.WriteLine($"  주소 {address + i} (0x{address + i:X4} / 1-based {10001 + address + i}) : {status}");
            }
        });
    }

    private async Task HandleReadHoldingRegistersAsync()
    {
        Console.WriteLine("\n--- [3] Read Holding Registers (FC 03 / 4x 읽기·쓰기 레지스터) ---");
        if (!TryReadUShort("시작 주소 (0-based, 예: 0): ", out var address) ||
            !TryReadCount("읽을 개수 (예: 4): ", out var count))
        {
            return;
        }

        await ExecuteSafelyAsync(async () =>
        {
            var values = await _client.ReadHoldingRegistersAsync(address, count);
            Console.WriteLine("[결과] Holding Registers 값:");
            for (var i = 0; i < values.Length; i++)
            {
                Console.WriteLine(
                    $"  주소 {address + i} (4{address + i + 1:D4}) : {values[i],5} (HEX: 0x{values[i]:X4})");
            }
        });
    }

    private async Task HandleReadInputRegistersAsync()
    {
        Console.WriteLine("\n--- [4] Read Input Registers (FC 04 / 3x 가상 센서 값) ---");
        if (!TryReadUShort("시작 주소 (0-based, 예: 0): ", out var address) ||
            !TryReadCount("읽을 개수 (예: 4): ", out var count))
        {
            return;
        }

        await ExecuteSafelyAsync(async () =>
        {
            var values = await _client.ReadInputRegistersAsync(address, count);
            Console.WriteLine("[결과] Input Registers (가상 센서 값):");
            for (var i = 0; i < values.Length; i++)
            {
                var addr = address + i;
                var hint = FormatSensorHint(addr, values[i]);
                Console.WriteLine($"  주소 {addr} (3{addr + 1:D4}) : {values[i],5} (HEX: 0x{values[i]:X4}){hint}");
            }
        });
    }

    private async Task HandleWriteSingleCoilAsync()
    {
        Console.WriteLine("\n--- [5] Write Single Coil (FC 05 / 0x 단일 접점 쓰기) ---");
        if (!TryReadUShort("대상 주소 (0-based, 예: 1): ", out var address))
        {
            return;
        }

        Console.Write("설정할 상태 [ON(1) / OFF(0)]: ");
        var raw = Console.ReadLine()?.Trim().ToUpperInvariant();
        bool? value = raw switch
        {
            "1" or "ON" or "TRUE" => true,
            "0" or "OFF" or "FALSE" => false,
            _ => null
        };

        if (value is null)
        {
            WriteColored("[입력 오류] 1(ON) 또는 0(OFF)을 입력해 주세요.", ConsoleColor.Yellow);
            return;
        }

        await ExecuteSafelyAsync(async () =>
        {
            await _client.WriteSingleCoilAsync(address, value.Value);
            WriteColored($"[성공] Coil[{address}] -> {(value.Value ? "ON(1)" : "OFF(0)")} 쓰기 완료", ConsoleColor.Green);
        });
    }

    private async Task HandleWriteSingleRegisterAsync()
    {
        Console.WriteLine("\n--- [6] Write Single Register (FC 06 / 4x 단일 레지스터 쓰기) ---");
        if (!TryReadUShort("대상 주소 (0-based, 예: 0): ", out var address) ||
            !TryReadUShort("기록할 값 (0 ~ 65535, 예: 325): ", out var value))
        {
            return;
        }

        await ExecuteSafelyAsync(async () =>
        {
            await _client.WriteSingleRegisterAsync(address, value);
            WriteColored($"[성공] Holding Register[{address}] -> {value} (0x{value:X4}) 쓰기 완료", ConsoleColor.Green);
        });
    }

    private async Task HandleWriteMultipleRegistersAsync()
    {
        Console.WriteLine("\n--- [7] Write Multiple Registers (FC 16 / 4x 다중 레지스터 쓰기) ---");
        if (!TryReadUShort("시작 주소 (0-based, 예: 0): ", out var startAddress))
        {
            return;
        }

        Console.Write("기록할 값들을 콤마(,)로 구분해 입력 (예: 310,1150,1,200): ");
        var raw = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            WriteColored("[입력 오류] 값이 비어 있습니다.", ConsoleColor.Yellow);
            return;
        }

        var tokens = raw.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var values = new ushort[tokens.Length];
        for (var i = 0; i < tokens.Length; i++)
        {
            if (!ushort.TryParse(tokens[i], out values[i]))
            {
                WriteColored($"[입력 오류] '{tokens[i]}'는 올바른 ushort(0~65535) 정수가 아닙니다.", ConsoleColor.Yellow);
                return;
            }
        }

        await ExecuteSafelyAsync(async () =>
        {
            await _client.WriteMultipleRegistersAsync(startAddress, values);
            var summary = string.Join(", ", values.Select((v, i) => $"[{startAddress + i}]={v}(0x{v:X4})"));
            WriteColored($"[성공] 다중 쓰기 완료 -> {summary}", ConsoleColor.Green);
        });
    }

    private async Task HandleAutoPollingAsync()
    {
        Console.WriteLine("\n--- [8] 자동 폴링 모니터링 (1초 주기) ---");
        Console.Write("대상 영역 선택 [1: Holding Register(FC03), 2: Input Register(FC04)]: ");
        var area = Console.ReadLine()?.Trim();
        if (area is not ("1" or "2"))
        {
            WriteColored("[입력 오류] 1 또는 2를 선택해 주세요.", ConsoleColor.Yellow);
            return;
        }

        if (!TryReadUShort("시작 주소 (0-based, 예: 0): ", out var address) ||
            !TryReadCount("모니터링 개수 (예: 4): ", out var count))
        {
            return;
        }

        var isHolding = area == "1";
        var areaLabel = isHolding ? "Holding Registers (4x)" : "Input Registers (3x)";
        var interval = TimeSpan.FromMilliseconds(Math.Max(200, _client.Options.PollingIntervalMs));

        Console.WriteLine();
        WriteColored($"[모니터링 시작] {areaLabel} [{address}..{address + count - 1}] (주기: {interval.TotalMilliseconds:F0}ms) - 아무 키나 누르면 종료합니다.", ConsoleColor.Cyan);

        using var timer = new PeriodicTimer(interval);

        // 첫 번째 읽기는 즉시 수행
        await PollOnceAsync(isHolding, address, count);

        while (!Console.KeyAvailable)
        {
            var tick = await timer.WaitForNextTickAsync();
            if (!tick || Console.KeyAvailable)
            {
                break;
            }

            await PollOnceAsync(isHolding, address, count);
        }

        // 종료를 위해 눌린 키 버퍼 비우기
        while (Console.KeyAvailable)
        {
            Console.ReadKey(intercept: true);
        }

        WriteColored("[모니터링 종료] 메뉴로 돌아갑니다.", ConsoleColor.Cyan);
    }

    private async Task PollOnceAsync(bool isHolding, ushort address, ushort count)
    {
        await ExecuteSafelyAsync(async () =>
        {
            var values = isHolding
                ? await _client.ReadHoldingRegistersAsync(address, count)
                : await _client.ReadInputRegistersAsync(address, count);

            var formatted = string.Join(" | ", values.Select((v, i) =>
            {
                var addr = address + i;
                var hint = isHolding ? string.Empty : FormatSensorHint(addr, v);
                return $"[{addr}]={v}(0x{v:X4}){hint}";
            }));

            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {formatted}");
        });
    }

    private async Task ExecuteSafelyAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (SlaveException ex)
        {
            WriteColored($"[Modbus 예외] {ModbusClientService.DescribeSlaveExceptionCode(ex.SlaveExceptionCode)}", ConsoleColor.Red);
            WriteColored($"              세부 정보: {ex.Message}", ConsoleColor.DarkRed);
        }
        catch (OperationCanceledException)
        {
            WriteColored($"[타임아웃] 서버({_client.Options.ServerIp}:{_client.Options.ServerPort}) 연결 시간이 초과되었습니다 ({_client.Options.ConnectTimeoutMs}ms).", ConsoleColor.Red);
            WriteColored("           Server 프로그램이 실행 중인지, IP/Port가 일치하는지 확인하세요.", ConsoleColor.Yellow);
        }
        catch (TimeoutException)
        {
            WriteColored($"[타임아웃] 서버 응답 시간이 초과되었습니다 (Read: {_client.Options.ReadTimeoutMs}ms / Write: {_client.Options.WriteTimeoutMs}ms).", ConsoleColor.Red);
            _client.Disconnect();
        }
        catch (SocketException ex)
        {
            WriteColored($"[연결 오류] 서버({_client.Options.ServerIp}:{_client.Options.ServerPort})와 통신할 수 없습니다: {ex.Message}", ConsoleColor.Red);
            WriteColored("            먼저 ModbusTutorial.Server가 실행 중인지 확인하세요.", ConsoleColor.Yellow);
            _client.Disconnect();
        }
        catch (IOException ex)
        {
            WriteColored($"[통신 오류] 네트워크 스트림 읽기/쓰기에 실패했습니다: {ex.Message}", ConsoleColor.Red);
            _client.Disconnect();
        }
        catch (Exception ex)
        {
            WriteColored($"[오류] 요청 처리 중 예외가 발생했습니다: {ex.Message}", ConsoleColor.Red);
            _client.Disconnect();
        }
    }

    private static string FormatSensorHint(int address, ushort rawValue) => address switch
    {
        0 => $" (온도 {rawValue / 10.0:F1}℃)",
        1 => $" (압력 {rawValue / 100.0:F2} bar)",
        2 => $" (습도 {rawValue / 10.0:F1}%)",
        3 => $" (유량 {rawValue} L/min)",
        _ => string.Empty
    };

    private static bool TryReadUShort(string prompt, out ushort value)
    {
        Console.Write(prompt);
        if (ushort.TryParse(Console.ReadLine()?.Trim(), out value))
        {
            return true;
        }

        WriteColored("[입력 오류] 0 ~ 65535 사이의 정수를 입력해 주세요.", ConsoleColor.Yellow);
        return false;
    }

    private static bool TryReadCount(string prompt, out ushort count)
    {
        if (TryReadUShort(prompt, out count) && count > 0)
        {
            return true;
        }

        if (count == 0)
        {
            WriteColored("[입력 오류] 읽을 개수는 1 이상이어야 합니다.", ConsoleColor.Yellow);
        }

        return false;
    }

    private void PrintWelcomeBanner()
    {
        Console.WriteLine("=================================================================");
        Console.WriteLine("  Modbus TCP 튜토리얼 클라이언트 (Master / 테스트 콘솔)");
        Console.WriteLine("=================================================================");
        Console.WriteLine($"  대상 서버 : {_client.Options.ServerIp}:{_client.Options.ServerPort}");
        Console.WriteLine($"  Slave ID  : {_client.Options.SlaveId} (TCP Unit ID)");
        Console.WriteLine("  주소 체계 : 프로토콜 기준 0-based (예: 40001 -> 주소 0)");
        Console.WriteLine("=================================================================");
    }

    private static void PrintMenu()
    {
        Console.WriteLine();
        Console.WriteLine("---------------------- Modbus TCP 메뉴 ----------------------");
        Console.WriteLine("  1. Read Coils               (FC 01 - 0x 출력 접점 읽기)");
        Console.WriteLine("  2. Read Discrete Inputs     (FC 02 - 1x 입력 접점 읽기)");
        Console.WriteLine("  3. Read Holding Registers   (FC 03 - 4x 레지스터 읽기)");
        Console.WriteLine("  4. Read Input Registers     (FC 04 - 3x 가상 센서 읽기)");
        Console.WriteLine("  5. Write Single Coil        (FC 05 - 0x 단일 접점 쓰기)");
        Console.WriteLine("  6. Write Single Register    (FC 06 - 4x 단일 레지스터 쓰기)");
        Console.WriteLine("  7. Write Multiple Registers (FC 16 - 4x 다중 레지스터 쓰기)");
        Console.WriteLine("  8. 자동 폴링 모니터링       (1초 주기 실시간 읽기)");
        Console.WriteLine("  0. 종료");
        Console.WriteLine("-------------------------------------------------------------");
    }

    private static void WriteColored(string message, ConsoleColor color)
    {
        var prev = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.WriteLine(message);
        Console.ForegroundColor = prev;
    }
}

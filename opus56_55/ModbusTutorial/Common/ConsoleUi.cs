using System.Net.Sockets;
using NModbus;

namespace ModbusTutorial.Common;

/// <summary>제목, 표, HEX, 오류 안내처럼 여러 Lesson이 함께 쓰는 콘솔 출력.</summary>
public static class ConsoleUi
{
    public static void Title(string text)
    {
        Console.WriteLine();
        WriteLineInColor(new string('=', 70), ConsoleColor.Cyan);
        WriteLineInColor($" {text}", ConsoleColor.Cyan);
        WriteLineInColor(new string('=', 70), ConsoleColor.Cyan);
    }

    public static void Section(string text)
    {
        Console.WriteLine();
        WriteLineInColor($"[{text}]", ConsoleColor.Yellow);
    }

    public static void Step(string text)
    {
        Console.WriteLine();
        WriteLineInColor($"> {text}", ConsoleColor.Green);
    }

    public static void Lines(params string[] lines)
    {
        foreach (string line in lines)
        {
            Console.WriteLine($"  {line}");
        }
    }

    public static void Table(string[] headers, params string[][] rows)
    {
        int[] widths = new int[headers.Length];
        for (int column = 0; column < headers.Length; column++)
        {
            widths[column] = rows.Select(row => DisplayWidth(row[column]))
                                 .Append(DisplayWidth(headers[column]))
                                 .Max();
        }

        PrintRow(headers);
        Console.WriteLine("  " + string.Join("  ", widths.Select(width => new string('-', width))));
        foreach (string[] row in rows)
        {
            PrintRow(row);
        }

        void PrintRow(string[] cells) =>
            Console.WriteLine("  " + string.Join("  ", cells.Select((cell, i) => PadRight(cell, widths[i]))));
    }

    /// <summary>바이트 배열을 "00 01 0A"처럼 두 자리 16진수로 바꾼다.</summary>
    public static string ToHex(IEnumerable<byte> bytes) =>
        string.Join(" ", bytes.Select(b => b.ToString("X2")));

    /// <summary>프레임 전체를 한 줄로 보여 준 다음 필드별로 나눠 보여 준다.</summary>
    public static void Frame(string direction, byte[] frame, IEnumerable<FrameField> fields)
    {
        Console.WriteLine();
        WriteLineInColor($"{direction}  {ToHex(frame)}", ConsoleColor.White);
        Console.WriteLine($"[{direction}]");
        foreach (FrameField field in fields)
        {
            Console.WriteLine($"{PadRight(ToHex(field.Bytes), 8)}{PadRight(field.Name, 17)}{field.Meaning}");
        }
    }

    public static void Error(string title, string cause, string solution)
    {
        Console.WriteLine();
        WriteLineInColor($"[오류] {title}", ConsoleColor.Red);
        Console.WriteLine($"  원인: {cause}");
        Console.WriteLine($"  해결: {solution}");
    }

    /// <summary>Lesson에서 처리하지 않은 예외를 원인과 해결 방법으로 바꿔 보여 준다.</summary>
    public static void CommunicationError(Exception exception)
    {
        switch (exception)
        {
            case SlaveException slaveException:
                Error($"Slave가 예외 코드 {slaveException.SlaveExceptionCode:X2}로 거절했습니다.",
                    "통신은 정상이지만 Slave가 요청을 처리할 수 없습니다.",
                    "Function Code, 주소, 개수를 메모리 맵과 비교하십시오.");
                break;

            case SocketException { SocketErrorCode: SocketError.ConnectionRefused }:
                Error("Slave에 연결하지 못했습니다.",
                    $"{ModbusSettings.IpAddress}:{ModbusSettings.Port}에서 기다리는 프로그램이 없습니다.",
                    "client 모드라면 다른 터미널에서 'dotnet run -- server'를 먼저 실행하십시오.");
                break;

            // NModbus의 응답 타임아웃은 TimeoutException이 아니라
            // SocketException(TimedOut)을 감싼 IOException으로 올라온다.
            case TimeoutException:
            case IOException { InnerException: SocketException { SocketErrorCode: SocketError.TimedOut } }:
                Error("제한 시간 안에 응답이 없습니다.",
                    "Unit ID가 다르거나 Slave가 멈췄거나 네트워크가 끊겼습니다.",
                    "Unit ID와 Slave의 실행 상태를 확인하십시오.");
                break;

            case InvalidDataException:
                Error("응답 프레임이 올바르지 않습니다.",
                    exception.Message,
                    "상대 프로그램이 Modbus TCP Slave가 맞는지 확인하십시오.");
                break;

            case IOException:
            case SocketException:
                Error("통신 중에 연결이 끊겼습니다.",
                    $"Slave가 종료됐거나 네트워크가 끊겼습니다. ({exception.GetBaseException().Message})",
                    "Slave가 실행 중인지 확인하고 Lesson을 다시 실행하십시오.");
                break;

            default:
                Error("예상하지 못한 오류가 발생했습니다.",
                    $"{exception.GetType().Name}: {exception.Message}",
                    "최근에 수정한 코드를 확인하십시오.");
                break;
        }
    }

    // 한글은 콘솔에서 두 칸을 차지한다. string.PadRight는 글자 수만 세므로
    // 화면에서 차지하는 칸 수를 직접 계산해야 표가 어긋나지 않는다.
    private static string PadRight(string text, int width) =>
        text + new string(' ', Math.Max(0, width - DisplayWidth(text)));

    private static int DisplayWidth(string text) =>
        text.Sum(c => c is (>= '\u1100' and <= '\u115F') or (>= '\u3000' and <= '\u30FF')
            or (>= '\u4E00' and <= '\u9FFF') or (>= '\uAC00' and <= '\uD7A3') ? 2 : 1);

    private static void WriteLineInColor(string text, ConsoleColor color)
    {
        Console.ForegroundColor = color;
        Console.WriteLine(text);
        Console.ResetColor();
    }
}

/// <summary>프레임을 화면에 분해해서 보여 줄 때의 한 줄.</summary>
public sealed record FrameField(byte[] Bytes, string Name, string Meaning);

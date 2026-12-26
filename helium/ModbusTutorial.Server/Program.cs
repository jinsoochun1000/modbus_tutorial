using System.Net.Sockets;
using System.Text;
using ModbusTutorial.Server.Models;
using ModbusTutorial.Server.Services;

// 한글 로그가 깨지지 않도록 콘솔 입출력 인코딩을 UTF-8로 설정합니다.
Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;

var options = ModbusServerOptions.Load();

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    Console.WriteLine();
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] 종료 신호(Ctrl+C)를 수신했습니다. 서버를 안전하게 종료합니다...");
    cts.Cancel();
};

try
{
    using var server = new ModbusSlaveServerService(options);
    await server.StartAsync(cts.Token);
}
catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse)
{
    Console.WriteLine($"[오류] 포트 {options.Port}번이 이미 다른 프로그램에서 사용 중입니다.");
    Console.WriteLine("       appsettings.json에서 Port 번호를 변경하거나 기존 프로세스를 종료한 뒤 다시 실행하세요.");
}
catch (FormatException ex)
{
    Console.WriteLine($"[오류] appsettings.json의 IP 주소 형식이 올바르지 않습니다: {options.IpAddress} ({ex.Message})");
}
catch (Exception ex)
{
    Console.WriteLine($"[예기치 않은 오류] {ex.Message}");
}
finally
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Modbus TCP 서버가 종료되었습니다.");
}

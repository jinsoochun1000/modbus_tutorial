using System.Text;
using ModbusTutorial.Client.Models;
using ModbusTutorial.Client.Services;
using ModbusTutorial.Client.UI;

// 한글 입출력이 깨지지 않도록 콘솔 인코딩을 UTF-8로 설정합니다.
Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;

var options = ModbusClientOptions.Load();

using var clientService = new ModbusClientService(options);
var menu = new ConsoleMenu(clientService);

await menu.RunAsync();

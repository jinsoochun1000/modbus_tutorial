using System.Diagnostics;
using System.Net.Sockets;
using ModbusTutorial.Common;
using NModbus;

namespace ModbusTutorial.Lessons;

public sealed class Lesson07 : ILesson
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    public int Number => 7;

    public string Title => "폴링 모니터";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        ConsoleUi.Section("학습 목표");
        ConsoleUi.Lines("주기적으로 값을 읽는 폴링을 구현하고, 그 사이에 쓰기 명령을 보낼 수 있다.");

        ConsoleUi.Section("개념 설명");
        ConsoleUi.Lines(
            "Slave는 먼저 알려 주지 않으므로 화면을 갱신하려면 Master가 반복해서 읽어야 합니다.",
            "- 연결은 한 번만 맺고 계속 씁니다. 매번 새로 연결하면 느리고 장비에 부담을 줍니다.",
            "- 주기는 장비가 응답할 수 있는 속도보다 여유 있게 잡습니다. 여기서는 1초입니다.",
            "- 읽기와 쓰기를 한 흐름에서 차례로 보내면 요청이 겹치지 않습니다.",
            "가상 온실은 환기팬이 켜져 있으면 1초마다 0.1°C씩 내려가고, 꺼져 있으면 올라갑니다.",
            "온도의 범위는 -5.0~40.0°C입니다.");

        ConsoleUi.Section("실행");
        if (Console.IsInputRedirected)
        {
            // 입력이 파일이나 파이프로 연결되면 Console.KeyAvailable을 쓸 수 없다.
            ConsoleUi.Lines("이 Lesson은 키 입력이 필요합니다. 터미널에서 직접 실행하십시오.");
            return;
        }

        using var client = new TcpClient();
        await client.ConnectAsync(ModbusSettings.IpAddress, ModbusSettings.Port, cancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromMilliseconds(ModbusSettings.ConnectTimeoutMs), cancellationToken);

        using IModbusMaster master = new ModbusFactory().CreateMaster(client);
        master.Transport.ReadTimeout = ModbusSettings.ResponseTimeoutMs;
        master.Transport.WriteTimeout = ModbusSettings.ResponseTimeoutMs;
        master.Transport.Retries = ModbusSettings.Retries;

        ConsoleUi.Lines("F: 환기팬 켜기/끄기   Q: 모니터 끝내기   (키가 듣지 않으면 한/영 키를 확인하십시오)");
        Console.WriteLine();

        bool running = true;
        while (running)
        {
            // 1. 읽기: 온도(FC 04)와 팬 상태(FC 01)
            var sincePoll = Stopwatch.StartNew();
            ushort[] registers = await master.ReadInputRegistersAsync(
                ModbusSettings.UnitId, ModbusSettings.InputRegisters.Temperature, 1).WaitAsync(cancellationToken);
            bool[] coils = await master.ReadCoilsAsync(
                ModbusSettings.UnitId, ModbusSettings.Coils.Fan, 1).WaitAsync(cancellationToken);
            bool fanOn = coils[0];

            ConsoleUi.Lines(
                $"{DateTime.Now:HH:mm:ss}  온도 {RegisterConverter.ToTemperature(registers[0]),5:F1}°C  " +
                $"환기팬 {(fanOn ? "켜짐" : "꺼짐")}");

            // 2. 다음 주기까지 키 입력을 확인한다. ReadKey만 쓰면 키를 누를 때까지 폴링이 멈추므로
            //    눌린 키가 있을 때만 읽는다. 짧게 쉬지 않으면 CPU를 계속 점유한다.
            bool pollNow = false;
            while (running && !pollNow && sincePoll.Elapsed < PollInterval)
            {
                if (!Console.KeyAvailable)
                {
                    await Task.Delay(50, cancellationToken);
                    continue;
                }

                switch (Console.ReadKey(intercept: true).Key)
                {
                    case ConsoleKey.F:
                        // 3. 쓰기(FC 05). 바뀐 상태를 바로 보여 주기 위해 다음 주기를 기다리지 않고 다시 읽는다.
                        await master.WriteSingleCoilAsync(
                            ModbusSettings.UnitId, ModbusSettings.Coils.Fan, !fanOn).WaitAsync(cancellationToken);
                        ConsoleUi.Lines($"          환기팬 {(fanOn ? "끄기" : "켜기")} 명령을 보냈습니다.");
                        pollNow = true;
                        break;

                    case ConsoleKey.Q:
                        running = false;
                        break;
                }
            }
        }

        ConsoleUi.Section("정리");
        ConsoleUi.Lines(
            "폴링은 '연결 1번, 읽기 여러 번'이다.",
            "한 연결에서는 요청을 하나씩 차례로 보내면 응답이 섞일 걱정이 없다.");

        ConsoleUi.Section("직접 해보기");
        ConsoleUi.Lines(
            "Lessons/Lesson07.cs에 L 키를 누르면 조명(Coil 2)이 바뀌는 기능을 추가하십시오.",
            "조명 상태도 함께 표시하려면 ReadCoilsAsync의 개수를 몇으로 바꿔야 합니까?");
    }
}

using ModbusTutorial.Common;

namespace ModbusTutorial.Lessons;

public sealed class Lesson02 : ILesson
{
    public int Number => 2;

    public string Title => "원시 프레임 읽기";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        ConsoleUi.Section("학습 목표");
        ConsoleUi.Lines("라이브러리 없이 FC03 요청을 만들어 보내고, 응답을 바이트 단위로 해석할 수 있다.");

        ConsoleUi.Section("개념 설명");
        ConsoleUi.Lines(
            "Modbus TCP 프레임은 MBAP 헤더(7바이트)와 PDU로 이루어집니다.",
            "- Transaction ID: 요청과 응답을 짝짓는 번호. Slave는 받은 값을 그대로 돌려줍니다.",
            "- Protocol ID   : Modbus는 항상 0",
            "- Length        : 이 필드 뒤에 오는 바이트 수 (Unit ID 포함)",
            "- Unit ID       : 대상 Slave 번호",
            "2바이트 값은 상위 바이트가 먼저 옵니다(빅엔디언). 00 FA = 250",
            "TCP는 프레임을 나눠서 전달할 수 있으므로, 헤더 7바이트를 먼저 읽고",
            "Length로 나머지 길이를 계산해 끝까지 읽어야 합니다.");

        ConsoleUi.Section("실행");
        using var client = new RawModbusClient();
        await client.ConnectAsync(ModbusSettings.IpAddress, ModbusSettings.Port, cancellationToken);

        ConsoleUi.Step("Holding Register 0번부터 4개 읽기");
        const ushort startAddress = 0;
        byte[] request = client.BuildReadRequest(
            ModbusSettings.UnitId, startAddress, ModbusSettings.HoldingRegisters.Count);
        ConsoleUi.Frame("TX", request, RawModbusClient.DescribeRequest(request));

        byte[] response = await client.ExchangeAsync(request, cancellationToken);
        RawModbusClient.ValidateResponse(request, response);
        ConsoleUi.Frame("RX", response, RawModbusClient.DescribeResponse(response, startAddress));

        if (!RawModbusClient.IsException(response))
        {
            Console.WriteLine();
            ConsoleUi.Lines(
                "Register 0 = 목표 온도(0.1°C 단위), Register 1 = 목표 습도(0.1% 단위)",
                "Register 2~3 = 보정 계수(float32). 두 레지스터를 합치는 방법은 Lesson 5에서 배웁니다.");
        }

        ConsoleUi.Step($"없는 주소 {ModbusSettings.MissingAddress}번 읽기 (예외 응답 관찰)");
        byte[] badRequest = client.BuildReadRequest(ModbusSettings.UnitId, ModbusSettings.MissingAddress, 1);
        ConsoleUi.Frame("TX", badRequest, RawModbusClient.DescribeRequest(badRequest));

        byte[] badResponse = await client.ExchangeAsync(badRequest, cancellationToken);
        RawModbusClient.ValidateResponse(badRequest, badResponse);
        ConsoleUi.Frame("RX", badResponse,
            RawModbusClient.DescribeResponse(badResponse, ModbusSettings.MissingAddress));

        ConsoleUi.Section("정리");
        ConsoleUi.Lines(
            "프레임 = MBAP 헤더 7바이트 + Function Code + 데이터",
            "응답을 쓰기 전에 Transaction ID, Protocol ID, Unit ID, Function Code를 확인한다.",
            "Function Code의 최상위 비트가 1이면(0x83) 예외 응답이고, 다음 바이트가 예외 코드다.");

        ConsoleUi.Section("직접 해보기");
        ConsoleUi.Lines(
            "Lessons/Lesson02.cs의 첫 요청에서 시작 주소를 2, 개수를 2로 바꾸십시오.",
            "실행하기 전에 TX와 RX의 HEX를 종이에 먼저 써 보고 비교하십시오.");
    }
}

using System.Buffers.Binary;
using System.Net.Sockets;

namespace ModbusTutorial.Common;

/// <summary>
/// Lesson 2에서 쓰는 학습용 클라이언트. 라이브러리 없이 FC03 프레임을 직접 만들고 해석한다.
///
/// Modbus TCP 프레임 = MBAP 헤더 7바이트 + PDU
///   MBAP: Transaction ID(2) + Protocol ID(2) + Length(2) + Unit ID(1)
///   PDU : Function Code(1) + 데이터
/// 2바이트 값은 모두 빅엔디언(상위 바이트 먼저)이다. x86/ARM PC는 리틀엔디언이므로
/// BitConverter 대신 순서를 명시하는 BinaryPrimitives를 쓴다.
/// </summary>
public sealed class RawModbusClient : IDisposable
{
    private const int MbapLength = 7;
    private const byte ReadHoldingRegisters = 0x03;
    private const byte ExceptionFlag = 0x80;

    private readonly TcpClient _client = new();
    private ushort _lastTransactionId;

    public async Task ConnectAsync(string ipAddress, int port, CancellationToken cancellationToken)
    {
        await _client.ConnectAsync(ipAddress, port, cancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromMilliseconds(ModbusSettings.ConnectTimeoutMs), cancellationToken);
    }

    /// <summary>Holding Register 읽기(FC03) 요청 프레임 12바이트를 만든다.</summary>
    public byte[] BuildReadRequest(byte unitId, ushort startAddress, ushort count)
    {
        // 요청마다 번호를 바꿔야 응답이 어느 요청에 대한 것인지 알 수 있다.
        _lastTransactionId++;

        byte[] frame = new byte[12];
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(0), _lastTransactionId);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(2), 0); // Protocol ID는 Modbus에서 항상 0
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4), 6); // 이 뒤에 오는 바이트 수: 1 + 1 + 2 + 2
        frame[6] = unitId;
        frame[7] = ReadHoldingRegisters;
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(8), startAddress);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(10), count);
        return frame;
    }

    /// <summary>요청을 보내고 응답 프레임 하나를 끝까지 읽는다. 내용 검사는 ValidateResponse가 맡는다.</summary>
    public async Task<byte[]> ExchangeAsync(byte[] request, CancellationToken cancellationToken)
    {
        // 사용자의 취소(Ctrl+C)와 제한 시간 중 먼저 오는 쪽에서 멈춘다.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ModbusSettings.ResponseTimeoutMs);

        try
        {
            NetworkStream stream = _client.GetStream();
            await stream.WriteAsync(request, timeout.Token);

            // TCP는 메시지가 아니라 바이트의 흐름이다. 한 번의 ReadAsync가 프레임의 일부만 돌려줄 수 있으므로
            // 요청한 길이가 찰 때까지 반복해서 읽는 ReadExactlyAsync를 쓴다.
            // 1) 길이가 고정된 MBAP 헤더 7바이트를 먼저 읽는다.
            byte[] header = new byte[MbapLength];
            await stream.ReadExactlyAsync(header, timeout.Token);

            // 2) Length는 Unit ID부터 센 길이다. Unit ID는 이미 헤더와 함께 읽었으므로 1을 뺀다.
            // 규격상 PDU는 최대 253바이트다. 이상한 길이를 믿고 기다리지 않도록 먼저 검사한다.
            int length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
            if (length is < 3 or > 254)
            {
                throw new InvalidDataException($"Length 값 {length}이(가) 허용 범위(3~254)를 벗어났습니다.");
            }

            byte[] frame = new byte[MbapLength + length - 1];
            header.CopyTo(frame, 0);
            await stream.ReadExactlyAsync(frame.AsMemory(MbapLength), timeout.Token);
            return frame;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"{ModbusSettings.ResponseTimeoutMs}ms 안에 응답이 오지 않았습니다.");
        }
    }

    /// <summary>응답이 방금 보낸 요청에 대한 것인지 검사한다. 맞지 않으면 InvalidDataException을 던진다.</summary>
    public static void ValidateResponse(byte[] request, byte[] response)
    {
        Check("Transaction ID", ReadUInt16(request, 0), ReadUInt16(response, 0));
        Check("Protocol ID", 0, ReadUInt16(response, 2));
        Check("Unit ID", request[6], response[6]);

        // 예외 응답은 요청한 Function Code에 0x80을 더해서 온다. 최상위 비트를 떼고 비교한다.
        Check("Function Code", request[7], response[7] & ~ExceptionFlag);

        if (IsException(response))
        {
            Check("예외 응답의 전체 길이", 9, response.Length);
            return;
        }

        int expectedByteCount = ReadUInt16(request, 10) * 2;
        Check("Byte Count", expectedByteCount, response[8]);
        Check("전체 길이", 9 + expectedByteCount, response.Length);

        static void Check(string name, int expected, int actual)
        {
            if (expected != actual)
            {
                throw new InvalidDataException($"{name}이(가) 맞지 않습니다. 기대값 {expected}, 받은 값 {actual}");
            }
        }
    }

    /// <summary>Function Code의 최상위 비트가 1이면(예: 0x83) 예외 응답이다.</summary>
    public static bool IsException(byte[] response) => (response[7] & ExceptionFlag) != 0;

    public static List<FrameField> DescribeRequest(byte[] frame)
    {
        List<FrameField> fields = DescribeHeader(frame);
        fields.Add(new FrameField(frame[7..8], "Function Code", "03 Read Holding Registers"));
        fields.Add(new FrameField(frame[8..10], "시작 주소", ReadUInt16(frame, 8).ToString()));
        fields.Add(new FrameField(frame[10..12], "개수", ReadUInt16(frame, 10).ToString()));
        return fields;
    }

    /// <summary>ValidateResponse를 통과한 응답을 필드별로 나눈다.</summary>
    public static List<FrameField> DescribeResponse(byte[] frame, ushort startAddress)
    {
        List<FrameField> fields = DescribeHeader(frame);

        if (IsException(frame))
        {
            fields.Add(new FrameField(frame[7..8], "Function Code", "03 + 80(HEX) = 예외 응답"));
            fields.Add(new FrameField(frame[8..9], "Exception Code", DescribeExceptionCode(frame[8])));
            return fields;
        }

        fields.Add(new FrameField(frame[7..8], "Function Code", "03 Read Holding Registers"));
        fields.Add(new FrameField(frame[8..9], "Byte Count", $"{frame[8]} (레지스터 {frame[8] / 2}개 x 2바이트)"));

        for (int offset = 9; offset < frame.Length; offset += 2)
        {
            int address = startAddress + (offset - 9) / 2;
            fields.Add(new FrameField(frame[offset..(offset + 2)], $"Register {address}", ReadUInt16(frame, offset).ToString()));
        }

        return fields;
    }

    public void Dispose() => _client.Dispose();

    private static List<FrameField> DescribeHeader(byte[] frame) =>
    [
        new FrameField(frame[0..2], "Transaction ID", ReadUInt16(frame, 0).ToString()),
        new FrameField(frame[2..4], "Protocol ID", $"{ReadUInt16(frame, 2)} (Modbus)"),
        new FrameField(frame[4..6], "Length", $"{ReadUInt16(frame, 4)} (뒤따르는 바이트 수)"),
        new FrameField(frame[6..7], "Unit ID", frame[6].ToString())
    ];

    private static string DescribeExceptionCode(byte code) => code switch
    {
        1 => "01 Illegal Function (지원하지 않는 기능)",
        2 => "02 Illegal Data Address (없는 주소)",
        3 => "03 Illegal Data Value (잘못된 값이나 개수)",
        4 => "04 Slave Device Failure (장비 내부 오류)",
        _ => $"{code:X2}"
    };

    private static ushort ReadUInt16(byte[] frame, int offset) =>
        BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(offset));
}

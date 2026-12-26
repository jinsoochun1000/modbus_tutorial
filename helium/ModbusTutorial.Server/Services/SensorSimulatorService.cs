using ModbusTutorial.Server.Models;

namespace ModbusTutorial.Server.Services;

/// <summary>
/// 백그라운드 태스크로 주기적으로 Input Register(3x)의 가상 센서 값을 랜덤 변동시키는 시뮬레이터입니다.
/// <para>
/// 실제 현장에서는 PLC의 아날로그 입력 모듈(AI)이 온도, 압력, 습도 등의 물리량을 읽어
/// Input Register에 주기적으로 갱신합니다.
/// </para>
/// </summary>
public sealed class SensorSimulatorService
{
    private readonly PlcMemoryMap _memoryMap;
    private readonly TimeSpan _interval;
    private readonly Random _random = new();

    /// <summary>
    /// <see cref="SensorSimulatorService"/>를 초기화합니다.
    /// </summary>
    /// <param name="memoryMap">갱신 대상 PLC 메모리 맵</param>
    /// <param name="intervalMs">갱신 주기(밀리초)</param>
    public SensorSimulatorService(PlcMemoryMap memoryMap, int intervalMs)
    {
        _memoryMap = memoryMap ?? throw new ArgumentNullException(nameof(memoryMap));
        _interval = TimeSpan.FromMilliseconds(Math.Max(200, intervalMs));
    }

    /// <summary>
    /// 취소 토큰이 요청될 때까지 주기적으로 가상 센서 값을 갱신하고 콘솔에 로그를 출력합니다.
    /// </summary>
    /// <param name="cancellationToken">종료 신호 토큰</param>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_interval);

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                UpdateSensorValues();
            }
        }
        catch (OperationCanceledException)
        {
            // 서버 종료 시 정상 취소 흐름
        }
    }

    private void UpdateSensorValues()
    {
        // 현재 값 기준으로 소폭 랜덤 변동하여 실제 센서처럼 자연스럽게 변화시킵니다.
        var temperature = ClampNext(_memoryMap.InputRegisters.GetInternalValue(PlcMemoryMap.AddrTemperature), -3, 3, 200, 350);
        var pressure = ClampNext(_memoryMap.InputRegisters.GetInternalValue(PlcMemoryMap.AddrPressure), -15, 15, 950, 1250);
        var humidity = ClampNext(_memoryMap.InputRegisters.GetInternalValue(PlcMemoryMap.AddrHumidity), -5, 5, 300, 700);
        var flowRate = ClampNext(_memoryMap.InputRegisters.GetInternalValue(PlcMemoryMap.AddrFlowRate), -4, 4, 80, 180);

        _memoryMap.InputRegisters.SetInternalValue(PlcMemoryMap.AddrTemperature, temperature);
        _memoryMap.InputRegisters.SetInternalValue(PlcMemoryMap.AddrPressure, pressure);
        _memoryMap.InputRegisters.SetInternalValue(PlcMemoryMap.AddrHumidity, humidity);
        _memoryMap.InputRegisters.SetInternalValue(PlcMemoryMap.AddrFlowRate, flowRate);

        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss}] [센서 갱신] " +
            $"온도(3x[0]): {temperature / 10.0:F1}℃ ({temperature}) | " +
            $"압력(3x[1]): {pressure / 100.0:F2} bar ({pressure}) | " +
            $"습도(3x[2]): {humidity / 10.0:F1}% ({humidity}) | " +
            $"유량(3x[3]): {flowRate} L/min");
    }

    private ushort ClampNext(ushort current, int minDelta, int maxDelta, int minValue, int maxValue)
    {
        var delta = _random.Next(minDelta, maxDelta + 1);
        return (ushort)Math.Clamp(current + delta, minValue, maxValue);
    }
}

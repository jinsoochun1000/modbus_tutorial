using System.Diagnostics;
using ModbusTutorial.Common;
using NModbus;

namespace ModbusTutorial.Slave;

/// <summary>
/// 가상 온실의 메모리 맵.
/// NModbus의 기본 저장소(DefaultSlaveDataStore)는 0~65535 전체 주소를 허용하므로 없는 주소를 읽어도
/// 0이 돌아온다. 실제 장비처럼 예외 02로 응답하도록 정의된 주소만 가진 저장소를 직접 만든다.
/// </summary>
public sealed class GreenhouseDataStore : ISlaveDataStore
{
    private const short MinTemperature = -50; // -5.0°C
    private const short MaxTemperature = 400; // 40.0°C

    // 통신 요청(NModbus 스레드)과 시뮬레이션 타이머가 같은 배열에 동시에 접근한다.
    // 모든 영역이 잠금 하나를 공유하므로 "팬 상태를 보고 온도를 바꾸는" 작업도 중간에 끼어들 수 없다.
    private readonly Lock _gate = new();

    private readonly bool[] _coils = new bool[ModbusSettings.Coils.Count];
    private readonly bool[] _discreteInputs = new bool[ModbusSettings.DiscreteInputs.Count];
    private readonly ushort[] _inputRegisters = new ushort[ModbusSettings.InputRegisters.Count];
    private readonly ushort[] _holdingRegisters = new ushort[ModbusSettings.HoldingRegisters.Count];

    public GreenhouseDataStore()
    {
        _coils[ModbusSettings.Coils.Fan] = false;
        _coils[ModbusSettings.Coils.Pump] = false;
        _coils[ModbusSettings.Coils.Light] = true;

        _discreteInputs[ModbusSettings.DiscreteInputs.DoorOpen] = false;
        _discreteInputs[ModbusSettings.DiscreteInputs.TankLow] = true;

        _inputRegisters[ModbusSettings.InputRegisters.Temperature] = 235; // 23.5°C
        _inputRegisters[ModbusSettings.InputRegisters.Humidity] = 600;    // 60.0%

        _holdingRegisters[ModbusSettings.HoldingRegisters.TargetTemperature] = 250; // 25.0°C
        _holdingRegisters[ModbusSettings.HoldingRegisters.TargetHumidity] = 650;    // 65.0%
        RegisterConverter.FromFloat(23.5f).CopyTo(_holdingRegisters, ModbusSettings.HoldingRegisters.Calibration);

        CoilDiscretes = new RangeCheckedPoints<bool>(_coils, _gate);
        CoilInputs = new RangeCheckedPoints<bool>(_discreteInputs, _gate);
        InputRegisters = new RangeCheckedPoints<ushort>(_inputRegisters, _gate);
        HoldingRegisters = new RangeCheckedPoints<ushort>(_holdingRegisters, _gate);
    }

    // NModbus의 이름이 헷갈리기 쉽다. CoilDiscretes가 Coil(FC 01/05/15)이고
    // CoilInputs가 Discrete Input(FC 02)이다.
    public IPointSource<bool> CoilDiscretes { get; }

    public IPointSource<bool> CoilInputs { get; }

    public IPointSource<ushort> InputRegisters { get; }

    public IPointSource<ushort> HoldingRegisters { get; }

    /// <summary>1초에 한 번 호출된다. 팬이 켜져 있으면 0.1°C 내리고, 꺼져 있으면 0.1°C 올린다.</summary>
    public void StepTemperature()
    {
        lock (_gate)
        {
            short current = RegisterConverter.ToInt16(_inputRegisters[ModbusSettings.InputRegisters.Temperature]);
            int next = current + (_coils[ModbusSettings.Coils.Fan] ? -1 : 1);
            short limited = (short)Math.Clamp(next, MinTemperature, MaxTemperature);
            _inputRegisters[ModbusSettings.InputRegisters.Temperature] = RegisterConverter.FromInt16(limited);
        }
    }

    // 없는 주소를 요청받으면 이 클래스가 예외를 던지고 NModbus가 받아서 예외 응답으로 바꾼다. 정상 흐름이다.
    // 하지만 Visual Studio는 받는 쪽이 외부 라이브러리이면 "처리되지 않은 예외"로 보고 실행을 멈춘다.
    // DebuggerNonUserCode를 붙이면 디버거가 이 클래스를 내 코드로 취급하지 않아 멈추지 않는다.
    // 이 클래스 안을 한 줄씩 디버깅하고 싶다면 이 특성을 잠시 지운다.
    [DebuggerNonUserCode]
    private sealed class RangeCheckedPoints<T>(T[] values, Lock gate) : IPointSource<T>
    {
        public T[] ReadPoints(ushort startAddress, ushort numberOfPoints)
        {
            CheckRange(startAddress, numberOfPoints);
            lock (gate)
            {
                // 원본 배열이 아닌 복사본을 돌려준다. 잠금을 푼 뒤에 값이 바뀌어도 응답이 섞이지 않는다.
                return values.AsSpan(startAddress, numberOfPoints).ToArray();
            }
        }

        public void WritePoints(ushort startAddress, T[] points)
        {
            CheckRange(startAddress, points.Length);
            lock (gate)
            {
                points.CopyTo(values, startAddress);
            }
        }

        private void CheckRange(ushort startAddress, int count)
        {
            // 시작 주소가 맞아도 끝 주소가 범위를 벗어나면 요청 전체를 거절해야 한다.
            // NModbus는 이 예외를 잡아서 "Function Code + 0x80, 예외 코드 02" 응답으로 바꿔 보낸다.
            if (startAddress + count > values.Length)
            {
                throw new InvalidModbusRequestException(SlaveExceptionCodes.IllegalDataAddress);
            }
        }
    }
}

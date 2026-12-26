namespace ModbusTutorial;

/// <summary>접속 정보, 타임아웃, 메모리 맵 주소를 한곳에 모은 상수.</summary>
public static class ModbusSettings
{
    // 자기 PC 안에서만 접속할 수 있는 루프백 주소다.
    // Modbus TCP에는 인증이 없으므로 실습용 Slave를 외부 네트워크에 노출하지 않는다.
    public const string IpAddress = "127.0.0.1";

    // Modbus TCP의 표준 포트는 502다. 하지만 502는 다른 Modbus 프로그램이 이미 쓰고 있거나,
    // OS에 따라 1024 미만 포트를 열 때 관리자 권한이 필요할 수 있어 실습에서는 5020을 쓴다.
    public const int Port = 5020;

    public const byte UnitId = 1;

    // 요청을 보낸 뒤 응답을 기다리는 시간(기본 2초).
    // NModbus의 기본값은 "무제한 대기"이므로 Master를 만들 때마다 반드시 지정해야 한다.
    public const int ResponseTimeoutMs = 2000;

    // TCP 연결 단계는 응답보다 길게 기다린다. Windows는 닫힌 포트에 연결하면 몇 번 더 시도한 뒤에야
    // "연결 거부"를 알려 주므로 2초가 넘게 걸린다. 여기도 2초로 끊으면 "연결 거부"와
    // "타임아웃"을 구분할 수 없게 된다.
    public const int ConnectTimeoutMs = 5000;

    // NModbus의 기본 재시도는 3회다. 그대로 두면 타임아웃 한 번이 8초 이상으로 늘어난다.
    // 0으로 두면 대기 시간이 ResponseTimeoutMs와 같아져 예측하기 쉽다.
    public const int Retries = 0;

    // Lesson 6에서 일부러 오류를 내기 위한 값
    public const byte MissingUnitId = 9;
    public const int ClosedPort = 5021;
    public const ushort MissingAddress = 100;

    // 아래 주소는 모두 0부터 시작하는 프로토콜 주소다.
    // 네 영역은 서로 다른 공간이므로 영역마다 0번이 따로 있다.

    public static class Coils
    {
        public const ushort Fan = 0;
        public const ushort Pump = 1;
        public const ushort Light = 2;
        public const ushort Count = 3;
    }

    public static class DiscreteInputs
    {
        public const ushort DoorOpen = 0;
        public const ushort TankLow = 1;
        public const ushort Count = 2;
    }

    public static class InputRegisters
    {
        public const ushort Temperature = 0;
        public const ushort Humidity = 1;
        public const ushort Count = 2;
    }

    public static class HoldingRegisters
    {
        public const ushort TargetTemperature = 0;
        public const ushort TargetHumidity = 1;

        // float32 하나가 레지스터 2개(2~3번)를 차지한다.
        public const ushort Calibration = 2;
        public const ushort Count = 4;
    }
}

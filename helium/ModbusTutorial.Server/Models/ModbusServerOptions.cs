using System.Text.Json;

namespace ModbusTutorial.Server.Models;

/// <summary>
/// Modbus TCP 서버(Slave / 가상 PLC) 실행 설정 모델입니다.
/// <para>
/// IP, Port, Slave ID(Unit ID) 등을 코드에서 분리하여 <c>appsettings.json</c>에서 손쉽게 변경할 수 있습니다.
/// 표준 Modbus TCP 포트는 502번이지만, 로컬 환경의 권한/충돌을 피하기 위해 기본값을 1502번으로 설정했습니다.
/// </para>
/// </summary>
public sealed class ModbusServerOptions
{
    /// <summary>수신 대기할 IP 주소 (기본값: 127.0.0.1, 로컬 루프백)</summary>
    public string IpAddress { get; set; } = "127.0.0.1";

    /// <summary>수신 대기할 TCP 포트 번호 (표준: 502, 충돌 방지 기본값: 1502)</summary>
    public int Port { get; set; } = 1502;

    /// <summary>
    /// Modbus Slave ID (TCP에서는 Unit ID라고도 부름, 유효 범위: 1~247).
    /// 하나의 IP 뒤에 여러 대의 직렬(RTU) 장비가 게이트웨이로 연결된 경우 장비를 구분하는 식별자입니다.
    /// </summary>
    public byte SlaveId { get; set; } = 1;

    /// <summary>각 메모리 영역(Coils, Discrete Inputs, Input/Holding Registers)의 포인트 개수</summary>
    public ushort RegisterCount { get; set; } = 20;

    /// <summary>가상 센서(Input Register) 값을 갱신하는 주기(밀리초)</summary>
    public int SensorUpdateIntervalMs { get; set; } = 1000;

    /// <summary>
    /// 실행 디렉터리의 <c>appsettings.json</c> 파일에서 설정을 로드합니다.
    /// 파일이 없으면 기본 설정값을 반환합니다.
    /// </summary>
    /// <param name="fileName">설정 파일 이름 (기본값: appsettings.json)</param>
    /// <returns>로드된 <see cref="ModbusServerOptions"/> 인스턴스</returns>
    public static ModbusServerOptions Load(string fileName = "appsettings.json")
    {
        var path = Path.Combine(AppContext.BaseDirectory, fileName);
        if (!File.Exists(path))
        {
            return new ModbusServerOptions();
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<ModbusServerOptions>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? new ModbusServerOptions();
    }
}

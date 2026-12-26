using System.Text.Json;

namespace ModbusTutorial.Client.Models;

/// <summary>
/// Modbus TCP 클라이언트(Master / 테스트 콘솔) 접속 설정 모델입니다.
/// <para>
/// 서버 IP, Port, Slave ID(Unit ID), 타임아웃 등을 <c>appsettings.json</c>에서 분리 관리합니다.
/// </para>
/// </summary>
public sealed class ModbusClientOptions
{
    /// <summary>접속할 Modbus TCP 서버(PLC) IP 주소</summary>
    public string ServerIp { get; set; } = "127.0.0.1";

    /// <summary>접속할 TCP 포트 번호 (표준: 502, 튜토리얼 기본값: 1502)</summary>
    public int ServerPort { get; set; } = 1502;

    /// <summary>
    /// 요청 대상 Slave ID (TCP Unit ID, 유효 범위: 1~247).
    /// Server에 등록된 Slave ID와 일치해야 응답을 받을 수 있습니다.
    /// </summary>
    public byte SlaveId { get; set; } = 1;

    /// <summary>TCP 연결 타임아웃(밀리초)</summary>
    public int ConnectTimeoutMs { get; set; } = 3000;

    /// <summary>응답 읽기 타임아웃(밀리초)</summary>
    public int ReadTimeoutMs { get; set; } = 3000;

    /// <summary>요청 쓰기 타임아웃(밀리초)</summary>
    public int WriteTimeoutMs { get; set; } = 3000;

    /// <summary>자동 폴링 모니터링 주기(밀리초)</summary>
    public int PollingIntervalMs { get; set; } = 1000;

    /// <summary>
    /// 실행 디렉터리의 <c>appsettings.json</c> 파일에서 설정을 로드합니다.
    /// 파일이 없으면 기본 설정값을 반환합니다.
    /// </summary>
    /// <param name="fileName">설정 파일 이름 (기본값: appsettings.json)</param>
    /// <returns>로드된 <see cref="ModbusClientOptions"/> 인스턴스</returns>
    public static ModbusClientOptions Load(string fileName = "appsettings.json")
    {
        var path = Path.Combine(AppContext.BaseDirectory, fileName);
        if (!File.Exists(path))
        {
            return new ModbusClientOptions();
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<ModbusClientOptions>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? new ModbusClientOptions();
    }
}

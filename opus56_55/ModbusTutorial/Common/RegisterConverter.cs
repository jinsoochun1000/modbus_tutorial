namespace ModbusTutorial.Common;

/// <summary>
/// 레지스터(부호 없는 16비트)와 실제 값 사이의 변환.
/// Modbus는 16비트 묶음만 전달할 뿐 형식을 알려 주지 않는다. 부호, 배율, 워드 순서는
/// 장비 매뉴얼을 보고 읽는 쪽이 맞춰야 한다.
/// </summary>
public static class RegisterConverter
{
    // 비트는 그대로 두고 해석만 바꾼다. 0xFFCE는 ushort로 65486, short로 -50이다.
    // unchecked를 써야 프로젝트의 overflow 검사 설정과 관계없이 항상 같은 결과가 나온다.
    public static short ToInt16(ushort register) => unchecked((short)register);

    public static ushort FromInt16(short value) => unchecked((ushort)value);

    /// <summary>0.1°C 단위의 int16 레지스터를 °C로 바꾼다.</summary>
    public static double ToTemperature(ushort register) => ToInt16(register) / 10.0;

    /// <summary>°C를 0.1°C 단위의 int16 레지스터로 바꾼다.</summary>
    public static ushort FromTemperature(double celsius)
    {
        // double은 0.1을 정확히 표현하지 못해 곱한 결과가 249.99999처럼 나올 수 있다.
        // 형 변환은 소수점 아래를 버리므로 먼저 반올림한다.
        // checked는 범위를 벗어난 값이 엉뚱한 온도로 바뀌어 장비에 쓰이는 것을 막는다.
        double scaled = Math.Round(celsius * 10, MidpointRounding.AwayFromZero);
        return FromInt16(checked((short)scaled));
    }

    /// <summary>0.1% 단위의 uint16 레지스터를 %로 바꾼다. 습도는 음수가 없으므로 부호 변환을 하지 않는다.</summary>
    public static double ToHumidity(ushort register) => register / 10.0;

    /// <summary>레지스터 2개를 float32로 합친다. 어느 쪽이 상위 워드인지는 호출하는 쪽이 정한다.</summary>
    public static float ToFloat(ushort highWord, ushort lowWord)
    {
        uint bits = ((uint)highWord << 16) | lowWord;
        return BitConverter.UInt32BitsToSingle(bits);
    }

    /// <summary>float32를 레지스터 2개로 나눈다. 결과는 [상위 워드, 하위 워드] 순서다.</summary>
    public static ushort[] FromFloat(float value)
    {
        uint bits = BitConverter.SingleToUInt32Bits(value);
        return [(ushort)(bits >> 16), (ushort)(bits & 0xFFFF)];
    }
}

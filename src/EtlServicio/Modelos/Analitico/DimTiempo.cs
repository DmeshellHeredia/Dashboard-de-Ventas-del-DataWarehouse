using System.Globalization;

namespace EtlServicio.Modelos.Analitico;

/// Fila de la dimensión tiempo (dim_tiempo) del esquema estrella.
/// La clave subrogada fecha_id es un entero con formato AAAAMMDD
/// (ej. 2024-01-15 -> 20240115).
public class DimTiempo
{
    public int      FechaId    { get; set; }   // AAAAMMDD
    public DateTime Fecha      { get; set; }
    public short    Anio       { get; set; }
    public byte     Trimestre  { get; set; }   // 1..4
    public byte     Mes        { get; set; }   // 1..12
    public string   NombreMes  { get; set; } = string.Empty;
    public byte     Dia        { get; set; }   // 1..31
    public byte     DiaSemana  { get; set; }   // 1=Lunes .. 7=Domingo (ISO-8601)
    public string   NombreDia  { get; set; } = string.Empty;

    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-ES");

    /// Genera la fila de dimensión tiempo a partir de una fecha.
    public static DimTiempo DesdeFecha(DateTime fecha)
    {
        var f = fecha.Date;
        // ISO-8601: Lunes=1 .. Domingo=7 (DayOfWeek pone Domingo=0).
        int diaSemanaIso = f.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)f.DayOfWeek;

        return new DimTiempo
        {
            FechaId   = f.Year * 10000 + f.Month * 100 + f.Day,
            Fecha     = f,
            Anio      = (short)f.Year,
            Trimestre = (byte)((f.Month - 1) / 3 + 1),
            Mes       = (byte)f.Month,
            NombreMes = Capitalizar(Espanol.DateTimeFormat.GetMonthName(f.Month)),
            Dia       = (byte)f.Day,
            DiaSemana = (byte)diaSemanaIso,
            NombreDia = Capitalizar(Espanol.DateTimeFormat.GetDayName(f.DayOfWeek)),
        };
    }

    private static string Capitalizar(string s) =>
        string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0], Espanol) + s.Substring(1);
}

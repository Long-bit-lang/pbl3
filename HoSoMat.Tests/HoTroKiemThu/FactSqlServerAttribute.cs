namespace HoSoMat.Tests.HoTroKiemThu;

/// <summary>Test cần SQL Server thật: tự bỏ qua khi chưa đặt biến môi trường HOSOMAT_SQLSERVER.</summary>
public sealed class FactSqlServerAttribute : FactAttribute
{
    public const string BienMoiTruong = "HOSOMAT_SQLSERVER";

    public FactSqlServerAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(BienMoiTruong)))
            Skip = $"Chưa đặt biến môi trường {BienMoiTruong} (chuỗi kết nối SQL Server dùng cho kiểm thử).";
    }
}

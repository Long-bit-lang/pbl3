using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HoSoMat.Tests.HoTroKiemThu;

/// <summary>
/// Ngay trước lần lưu đầu tiên, <paramref name="ghiChen"/> ghi vào CSDL như một yêu cầu khác chen vào giữa bước kiểm tra
/// và lúc lưu của service (đua trên chỉ mục duy nhất). Gắn qua <see cref="CsdlKiemThu.TaoUowFactory"/>.
/// </summary>
public sealed class GhiChenTruocKhiLuu(Action ghiChen) : SaveChangesInterceptor
{
    private bool _daChay;

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!_daChay)
        {
            _daChay = true;
            ghiChen();
        }
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}

/// <summary>Khi <paramref name="matKetNoi"/> trả true, mọi câu lệnh đọc CSDL lỗi như mất kết nối.</summary>
public sealed class LoiKhiDocCsdl(Func<bool> matKetNoi) : DbCommandInterceptor
{
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        => matKetNoi()
            ? throw new InvalidOperationException("Mất kết nối CSDL.")
            : base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
}

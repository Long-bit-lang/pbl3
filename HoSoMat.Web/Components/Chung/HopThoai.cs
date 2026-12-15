namespace HoSoMat.Web.Components.Chung;

/// <summary>
/// Hộp thoại xác nhận dùng chung của một mạch Blazor (scoped). Trang gọi <see cref="XacNhanAsync"/>;
/// <c>KhungHopThoai</c> trong layout vẽ hộp thoại và chuyển câu trả lời về.
/// </summary>
public sealed class HopThoai
{
    private TaskCompletionSource<bool>? _traLoi;

    internal CauHoiXacNhan? CauHoi { get; private set; }

    internal event Action? ThayDoi;

    /// <summary>
    /// true nếu người dùng bấm nút đồng ý; false nếu bấm Hủy, nhấn Esc, rời trang, hoặc có câu hỏi khác thay chỗ.
    /// </summary>
    public Task<bool> XacNhanAsync(string noiDung, string tieuDe = "Xác nhận", string nutDongY = "Đồng ý",
        bool nguyHiem = false)
    {
        _traLoi?.TrySetResult(false);
        _traLoi = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        CauHoi = new CauHoiXacNhan(tieuDe, noiDung, nutDongY, nguyHiem);
        ThayDoi?.Invoke();
        return _traLoi.Task;
    }

    internal void TraLoi(bool dongY)
    {
        var traLoi = _traLoi;
        _traLoi = null;
        CauHoi = null;
        ThayDoi?.Invoke();
        traLoi?.TrySetResult(dongY);
    }
}

/// <param name="NguyHiem">Thao tác khó hoàn tác (xóa, bỏ cuộc): nút đỏ, tiêu điểm đặt sẵn ở nút Hủy.</param>
internal sealed record CauHoiXacNhan(string TieuDe, string NoiDung, string NutDongY, bool NguyHiem);

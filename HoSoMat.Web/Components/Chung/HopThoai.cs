namespace HoSoMat.Web.Components.Chung;

/// <summary>
/// Hộp thoại dùng chung của một mạch Blazor (scoped): xác nhận, thông báo, báo lỗi, nhập một chuỗi. Trang gọi một hàm
/// ...Async rồi chờ; <c>KhungHopThoai</c> trong layout vẽ hộp thoại và chuyển câu trả lời về. Mỗi lúc chỉ có một hộp:
/// hộp mới thay chỗ hộp đang mở, và hộp cũ nhận câu trả lời như khi bấm Hủy. Rời trang khi hộp còn mở cũng là Hủy, nên
/// trang đang chờ không bị treo. Không giữ cờ bận của trang trong lúc chờ (ChayAsync); trang tự giữ cờ của luồng thao
/// tác để nút đã bấm không mở luồng thứ hai.
/// </summary>
public sealed class HopThoai
{
    private TaskCompletionSource<string?>? _traLoi;

    internal CauHoiHopThoai? CauHoi { get; private set; }

    internal event Action? ThayDoi;

    /// <summary>
    /// true nếu người dùng bấm nút đồng ý; false nếu bấm Hủy, nhấn Esc, rời trang, hoặc có hộp khác thay chỗ.
    /// </summary>
    /// <param name="nguyHiem">Thao tác khó hoàn tác (xóa, bỏ cuộc): nút đỏ, tiêu điểm đặt sẵn ở nút Hủy.</param>
    public async Task<bool> XacNhanAsync(string noiDung, string tieuDe = "Xác nhận", string nutDongY = "Đồng ý",
        bool nguyHiem = false)
        => await HoiAsync(new(LoaiHopThoai.XacNhan, tieuDe, noiDung, nutDongY, nguyHiem)) is not null;

    /// <summary>Thông báo có một nút Đóng (Enter hay Esc cũng đóng); xong khi hộp đóng.</summary>
    public Task ThongBaoAsync(string noiDung, string tieuDe = "Thông báo")
        => HoiAsync(new(LoaiHopThoai.ThongBao, tieuDe, noiDung, "Đóng"));

    /// <summary>Báo lỗi có một nút Đóng (Enter hay Esc cũng đóng); xong khi hộp đóng.</summary>
    public Task LoiAsync(string noiDung, string tieuDe = "Lỗi")
        => HoiAsync(new(LoaiHopThoai.Loi, tieuDe, noiDung, "Đóng"));

    /// <summary>
    /// Nhập một chuỗi: trả chữ đã nhập (có thể rỗng) khi bấm Đồng ý; null khi bấm Hủy, nhấn Esc, rời trang, hoặc có
    /// hộp khác thay chỗ. Người gọi tự kiểm tra chữ nhập.
    /// </summary>
    /// <param name="nhan">Nhãn của ô nhập.</param>
    /// <param name="nhieuDong">Ô nhiều dòng: Enter xuống dòng chứ không đồng ý.</param>
    /// <param name="doDaiToiDa">Số ký tự tối đa của ô nhập, bằng giới hạn của BLL.</param>
    /// <param name="laMatKhau">
    /// Ô mật khẩu mới (một dòng, autocomplete="new-password" để trình quản lý mật khẩu không điền mật khẩu của chính
    /// người đang dùng); chữ đã nhập bị xóa khỏi khung ngay khi hộp đóng.
    /// </param>
    public Task<string?> NhapChuoiAsync(string nhan, string tieuDe, string giaTriMacDinh = "", bool nhieuDong = false,
        int? doDaiToiDa = null, bool laMatKhau = false)
        => HoiAsync(new(LoaiHopThoai.NhapChuoi, tieuDe, nhan, "Đồng ý", GiaTriMacDinh: giaTriMacDinh,
            NhieuDong: nhieuDong && !laMatKhau, DoDaiToiDa: doDaiToiDa, LaMatKhau: laMatKhau));

    private Task<string?> HoiAsync(CauHoiHopThoai cauHoi)
    {
        _traLoi?.TrySetResult(null);
        _traLoi = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        CauHoi = cauHoi;
        ThayDoi?.Invoke();
        return _traLoi.Task;
    }

    /// <summary>
    /// Đóng hộp <paramref name="cauHoi"/> nếu nó còn đang mở. <paramref name="traLoi"/> null là Hủy; khác null là Đồng
    /// ý hay Đóng (kèm chữ đã nhập). Bấm đúp chỉ trả lời một lần: lần bấm thứ hai có thể tới sau khi hộp kế tiếp của
    /// cùng luồng đã mở (mạng chậm), và nó không được trả lời thay cho hộp đó.
    /// </summary>
    internal void TraLoi(CauHoiHopThoai cauHoi, string? traLoi)
    {
        if (!ReferenceEquals(CauHoi, cauHoi) || _traLoi is not { } cho)
            return;
        _traLoi = null;
        CauHoi = null;
        ThayDoi?.Invoke();
        cho.TrySetResult(traLoi);
    }
}

internal enum LoaiHopThoai { XacNhan, ThongBao, Loi, NhapChuoi }

/// <param name="NoiDung">Câu hỏi, lời thông báo, hay nhãn của ô nhập (NhapChuoi).</param>
/// <param name="NguyHiem">Thao tác khó hoàn tác (xóa, bỏ cuộc): nút đỏ, tiêu điểm đặt sẵn ở nút Hủy.</param>
internal sealed record CauHoiHopThoai(LoaiHopThoai Loai, string TieuDe, string NoiDung, string NutDongY,
    bool NguyHiem = false, string GiaTriMacDinh = "", bool NhieuDong = false, int? DoDaiToiDa = null,
    bool LaMatKhau = false);

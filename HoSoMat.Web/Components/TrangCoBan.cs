using System.Data.Common;
using HoSoMat.BLL.Exceptions;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.Web.Components;

/// <summary>
/// Lớp cơ sở của trang tương tác: chạy thao tác nghiệp vụ lần lượt từng cái (bấm đúp hay Enter lặp không gửi hai
/// lần), đổi ngoại lệ thành dòng thông báo tiếng Việt và hủy việc đang chờ (CSDL, AI) khi người dùng rời trang.
/// Mẫu dùng: <c>&lt;ThongDiep DangBan="DangBan" Loi="@Loi" ThongBao="@ThongBao" KhiDong="XoaThongDiep" /&gt;</c>
/// ngay dưới h1 (tham số kiểu string phải có @, thiếu thì Razor truyền nguyên chữ "Loi"), nút thao tác
/// <c>disabled="@DangBan"</c>.
/// </summary>
public abstract class TrangCoBan : ComponentBase, IDisposable
{
    // Không Dispose: đọc Token sau khi hủy vẫn an toàn (thao tác đang chờ có thể còn chạy tiếp sau khi trang bị bỏ).
    private readonly CancellationTokenSource _roiTrang = new();

    [Inject] private ILoggerFactory NhatKy { get; set; } = default!;

    [Inject] protected NavigationManager Nav { get; set; } = default!;

    /// <summary>Bị hủy khi trang bị bỏ (chuyển trang, đóng thẻ, mạch ngắt hẳn).</summary>
    protected CancellationToken KhiRoiTrang => _roiTrang.Token;

    /// <summary>Trang đã bị bỏ: không cập nhật giao diện, không chuyển trang nữa.</summary>
    protected bool DaRoi => _roiTrang.IsCancellationRequested;

    /// <summary>Đang chạy một thao tác: trang khóa nút và ô nhập của mình.</summary>
    protected bool DangBan { get; private set; }

    /// <summary>Dòng lỗi (đỏ) của thao tác gần nhất.</summary>
    protected string? Loi { get; set; }

    /// <summary>Dòng thông báo (xanh) của thao tác gần nhất.</summary>
    protected string? ThongBao { get; set; }

    /// <summary>
    /// Chạy một thao tác: bỏ qua (trả false) nếu thao tác trước chưa xong, xóa thông báo cũ và bật
    /// <see cref="DangBan"/>. Thao tác tự đặt <see cref="ThongBao"/> được; <paramref name="thongBaoThanhCong"/> (nếu có)
    /// thay nó khi xong. Trả về true nếu thành công. Không gọi lồng nhau; hỏi xác nhận (HopThoai) trước khi gọi.
    /// </summary>
    protected async Task<bool> ChayAsync(Func<CancellationToken, Task> thaoTac, string? thongBaoThanhCong = null)
    {
        if (DangBan)
            return false;
        DangBan = true;
        Loi = ThongBao = null;
        try
        {
            await thaoTac(KhiRoiTrang);
            if (thongBaoThanhCong is not null)
                ThongBao = thongBaoThanhCong;
            return true;
        }
        catch (Exception ex) when (DaRoi && (ex is OperationCanceledException or DbException
                                             || ex.InnerException is DbException))
        {
            // Người dùng đã rời trang: không còn ai để báo. Hủy giữa lúc truy vấn chạy thì SqlClient ném SqlException
            // ("Operation cancelled by user") chứ không phải OperationCanceledException, lần lưu bị hủy còn bị EF bọc
            // trong DbUpdateException: ghi Debug để chuyển trang không thành lỗi giả trong nhật ký. Lỗi khác vẫn qua
            // BaoLoi để lỗi thật không bị giấu.
            NhatKy.CreateLogger(GetType()).LogDebug(ex, "Bỏ dở thao tác vì đã rời trang {Trang}", GetType().Name);
        }
        catch (Exception ex)
        {
            BaoLoi(ex);
        }
        finally
        {
            DangBan = false;
        }
        return false;
    }

    /// <summary>
    /// Hiện lỗi lên trang: người dùng tự hủy (nút Hủy) thành dòng xanh "Đã hủy thao tác.", còn lại xem
    /// <see cref="MoTaLoi"/>.
    /// </summary>
    protected void BaoLoi(Exception ex)
    {
        if (ex is OperationCanceledException)
            ThongBao = "Đã hủy thao tác.";
        else
            Loi = MoTaLoi(ex);
    }

    /// <summary>
    /// Câu báo lỗi cho người dùng: lỗi nghiệp vụ giữ nguyên văn; lỗi khác ghi nhật ký máy chủ và chỉ báo chung chung
    /// (không lộ chi tiết SQL). Ghi trùng khóa (hai thẻ cùng làm một việc) thì mời thử lại.
    /// </summary>
    protected string MoTaLoi(Exception ex)
    {
        switch (ex)
        {
            case NghiepVuException: // gồm KhongDuQuyenException, KhongTimThayException
                return ex.Message;
            case DbUpdateException:
                NhatKy.CreateLogger(GetType()).LogWarning(ex, "Xung đột ghi dữ liệu ở trang {Trang}", GetType().Name);
                return "Dữ liệu vừa thay đổi ở một thẻ hoặc cửa sổ khác. Hãy thử lại.";
            default:
                NhatKy.CreateLogger(GetType()).LogError(ex, "Lỗi chưa xử lý ở trang {Trang}", GetType().Name);
                return "Đã xảy ra lỗi không mong muốn. Hãy thử lại sau ít phút.";
        }
    }

    /// <summary>Xóa hai dòng thông báo (nút đóng của <c>ThongDiep</c>).</summary>
    protected void XoaThongDiep() => Loi = ThongBao = null;

    /// <summary>Chuyển trang sau một thao tác, trừ khi người dùng đã rời trang này trong lúc chờ.</summary>
    /// <param name="thayThe">Thay mục lịch sử hiện tại: nút Back không quay lại trang vừa xong việc.</param>
    protected void DiToi(string diaChi, bool thayThe = false)
    {
        if (!DaRoi)
            Nav.NavigateTo(diaChi, replace: thayThe);
    }

    public void Dispose()
    {
        _roiTrang.Cancel();
        KhiRoi();
    }

    /// <summary>Dọn dẹp riêng của trang khi bị bỏ (hủy đăng ký sự kiện, dừng đồng hồ, lưu dở...).</summary>
    protected virtual void KhiRoi() { }
}

using HoSoMat.BLL.Exceptions;
using Microsoft.AspNetCore.Components;

namespace HoSoMat.Web.Components;

/// <summary>
/// Lớp cơ sở của trang tương tác: chạy thao tác nghiệp vụ lần lượt từng cái (bấm đúp hay Enter lặp không gửi hai
/// lần), đổi ngoại lệ thành dòng thông báo tiếng Việt và hủy việc đang chờ (CSDL, AI) khi người dùng rời trang.
/// </summary>
public abstract class TrangCoBan : ComponentBase, IDisposable
{
    // Không Dispose: đọc Token sau khi hủy vẫn an toàn (thao tác đang chờ có thể còn chạy tiếp sau khi trang bị bỏ).
    private readonly CancellationTokenSource _roiTrang = new();

    [Inject] private ILoggerFactory NhatKy { get; set; } = default!;

    /// <summary>Bị hủy khi trang bị bỏ (chuyển trang, đóng thẻ, mạch ngắt hẳn).</summary>
    protected CancellationToken KhiRoiTrang => _roiTrang.Token;

    /// <summary>Đang chạy một thao tác: trang khóa nút và ô nhập của mình.</summary>
    protected bool DangBan { get; private set; }

    /// <summary>Dòng lỗi (đỏ) của thao tác gần nhất.</summary>
    protected string? Loi { get; set; }

    /// <summary>Dòng thông báo (xanh) của thao tác gần nhất.</summary>
    protected string? ThongBao { get; set; }

    /// <summary>
    /// Chạy một thao tác: bỏ qua nếu thao tác trước chưa xong, xóa thông báo cũ và bật <see cref="DangBan"/>. Lỗi nghiệp
    /// vụ hiện nguyên văn; lỗi khác được ghi nhật ký máy chủ và chỉ báo chung chung. Trả về true nếu thành công.
    /// Không gọi lồng nhau; hỏi xác nhận (HopThoai) trước khi gọi, không đặt bên trong.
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
            ThongBao = thongBaoThanhCong;
            return true;
        }
        catch (NghiepVuException ex) // gồm KhongDuQuyenException, KhongTimThayException
        {
            Loi = ex.Message;
        }
        catch (OperationCanceledException) when (KhiRoiTrang.IsCancellationRequested)
        {
            // Người dùng đã rời trang: không còn ai để báo.
        }
        catch (Exception ex)
        {
            NhatKy.CreateLogger(GetType()).LogError(ex, "Lỗi chưa xử lý ở trang {Trang}", GetType().Name);
            Loi = "Đã xảy ra lỗi không mong muốn. Hãy thử lại sau ít phút.";
        }
        finally
        {
            DangBan = false;
        }
        return false;
    }

    public void Dispose()
    {
        _roiTrang.Cancel();
        KhiRoi();
    }

    /// <summary>Dọn dẹp riêng của trang khi bị bỏ (hủy đăng ký sự kiện, lưu dở...).</summary>
    protected virtual void KhiRoi() { }
}

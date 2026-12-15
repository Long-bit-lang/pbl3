using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using HoSoMat.BLL.Exceptions;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Lớp cơ sở của mọi ViewModel màn hình.</summary>
public abstract partial class ViewModelBase : ObservableObject
{
    private int _soViecDangChay;

    /// <summary>Đang xử lý: vỏ ứng dụng hiện thanh chờ, màn hình tự khóa nút/ô nhập của mình.</summary>
    [ObservableProperty]
    private bool _dangBan;

    /// <summary>Dòng lỗi (đỏ) – vỏ ứng dụng tự hiển thị khi đã đăng nhập.</summary>
    [ObservableProperty]
    private string? _thongBaoLoi;

    /// <summary>Dòng thông báo (xanh) – vỏ ứng dụng tự hiển thị khi đã đăng nhập.</summary>
    [ObservableProperty]
    private string? _thongBao;

    /// <summary>Hiện trên thanh trên cùng. Nếu tiêu đề đổi sau khi tải, gọi OnPropertyChanged(nameof(TieuDe)).</summary>
    public virtual string TieuDe => "";

    /// <summary>Gọi một lần ngay sau khi màn hình được mở; dùng để tải dữ liệu.</summary>
    public virtual Task KhiMoAsync(object? thamSo) => Task.CompletedTask;

    /// <summary>Gọi khi rời màn hình (hoặc đóng ứng dụng): dừng timer, hủy tác vụ đang chạy.</summary>
    public virtual void KhiRoi() { }

    /// <summary>
    /// Hỏi trước khi người dùng tự rời màn hình (menu, Quay lại, Đăng xuất, đóng cửa sổ).
    /// Trả về false để ở lại; màn hình có dữ liệu chưa lưu thì ghi đè.
    /// </summary>
    public virtual bool CoTheRoi() => true;

    /// <summary>
    /// Chạy một thao tác: bật <see cref="DangBan"/>, xóa thông báo cũ và đổi ngoại lệ thành thông báo tiếng Việt.
    /// Trả về true nếu thao tác thành công (có thể gọi lồng nhau).
    /// </summary>
    protected async Task<bool> ChayAsync(Func<Task> viec, string? thongBaoThanhCong = null)
    {
        if (_soViecDangChay++ == 0)
        {
            ThongBaoLoi = null;
            ThongBao = null;
            DangBan = true;
        }

        try
        {
            await viec();
            if (thongBaoThanhCong is not null) ThongBao = thongBaoThanhCong;
            return true;
        }
        catch (NghiepVuException ex)   // gồm cả KhongDuQuyenException, KhongTimThayException
        {
            ThongBaoLoi = ex.Message;
            return false;
        }
        catch (OperationCanceledException)
        {
            ThongBao = "Đã hủy thao tác.";
            return false;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            ThongBaoLoi = "Đã xảy ra lỗi không mong muốn: " + ex.Message;
            return false;
        }
        finally
        {
            if (--_soViecDangChay == 0) DangBan = false;
        }
    }
}

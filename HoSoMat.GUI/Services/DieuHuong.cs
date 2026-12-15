using System.Diagnostics;
using HoSoMat.BLL.Exceptions;
using HoSoMat.GUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace HoSoMat.GUI.Services;

/// <summary>Hiện thực điều hướng: tạo ViewModel bằng ActivatorUtilities và giữ ngăn xếp (kiểu VM, tham số).</summary>
public sealed class DieuHuong : IDieuHuong
{
    private sealed record MucLichSu(Type KieuViewModel, object? ThamSo);

    private readonly IServiceProvider _dichVu;
    private readonly Stack<MucLichSu> _lichSu = new();
    private MucLichSu? _mucHienTai;

    public DieuHuong(IServiceProvider dichVu) => _dichVu = dichVu;

    public ViewModelBase? ManHinhHienTai { get; private set; }

    public event EventHandler? ManHinhThayDoi;

    public bool CoTheQuayLai => _lichSu.Count > 0;

    public Task DiToiAsync<TViewModel>(object? thamSo = null) where TViewModel : ViewModelBase
        => DiToiAsync(typeof(TViewModel), thamSo);

    public Task DiToiAsync(Type kieuViewModel, object? thamSo = null)
    {
        if (!typeof(ViewModelBase).IsAssignableFrom(kieuViewModel))
            throw new ArgumentException($"{kieuViewModel.Name} không phải ViewModelBase.", nameof(kieuViewModel));

        var muc = new MucLichSu(kieuViewModel, thamSo);
        var vm = Tao(muc);   // tạo trước: nếu lỗi thì màn hình và lịch sử giữ nguyên
        if (_mucHienTai is not null) _lichSu.Push(_mucHienTai);
        return MoAsync(muc, vm);
    }

    public void CapNhatThamSo(object? thamSo)
    {
        if (_mucHienTai is not null) _mucHienTai = _mucHienTai with { ThamSo = thamSo };
    }

    public Task QuayLaiAsync()
    {
        if (_lichSu.Count == 0) return Task.CompletedTask;
        var vm = Tao(_lichSu.Peek());
        return MoAsync(_lichSu.Pop(), vm);
    }

    public void XoaLichSu()
    {
        _lichSu.Clear();
        _mucHienTai = null;
    }

    private ViewModelBase Tao(MucLichSu muc)
        => (ViewModelBase)ActivatorUtilities.CreateInstance(_dichVu, muc.KieuViewModel);

    private async Task MoAsync(MucLichSu muc, ViewModelBase vm)
    {
        try
        {
            ManHinhHienTai?.KhiRoi();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);   // lỗi dọn dẹp không được chặn việc chuyển màn hình
        }

        _mucHienTai = muc;
        ManHinhHienTai = vm;
        ManHinhThayDoi?.Invoke(this, EventArgs.Empty);

        try
        {
            await vm.KhiMoAsync(muc.ThamSo);
        }
        catch (OperationCanceledException)
        {
            // Người dùng rời màn hình khi đang tải: bỏ qua.
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            vm.ThongBaoLoi = ex is NghiepVuException ? ex.Message : "Không tải được màn hình: " + ex.Message;
        }
    }
}

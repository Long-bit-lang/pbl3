using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Một nút trên cây nội dung vụ án của màn hình Quản lý vụ án.</summary>
public partial class QuanLyVuAnNut : ObservableObject
{
    private readonly Func<QuanLyVuAnForm> _taoForm;

    public QuanLyVuAnNut(string khoa, string ten, Func<QuanLyVuAnForm> taoForm, string ghiChu = "")
    {
        Khoa = khoa;
        Ten = ten;
        _taoForm = taoForm;
        GhiChu = ghiChu.Length == 0 ? "" : "  · " + ghiChu;
    }

    /// <summary>Khóa ổn định qua các lần tải lại (vd "nv:3") để chọn lại đúng nút.</summary>
    public string Khoa { get; }
    public string Ten { get; }
    public string GhiChu { get; }
    public QuanLyVuAnNut? Cha { get; private set; }
    public ObservableCollection<QuanLyVuAnNut> Con { get; } = new();

    [ObservableProperty]
    private bool _moRong;

    [ObservableProperty]
    private bool _duocChon;

    /// <summary>Tạo form mới từ dữ liệu đã tải (nên gọi lại để hoàn tác thay đổi chưa lưu).</summary>
    public QuanLyVuAnForm TaoForm() => _taoForm();

    public QuanLyVuAnNut Them(QuanLyVuAnNut con)
    {
        con.Cha = this;
        Con.Add(con);
        return con;
    }

    public IEnumerable<QuanLyVuAnNut> VaConChau()
        => new[] { this }.Concat(Con.SelectMany(c => c.VaConChau()));
}

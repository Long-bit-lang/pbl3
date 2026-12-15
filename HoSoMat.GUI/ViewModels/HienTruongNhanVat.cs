using HoSoMat.DTO;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Một nhân vật trong danh sách bên phải màn hình hiện trường.</summary>
public sealed class HienTruongNhanVat
{
    public HienTruongNhanVat(NhanVatCongKhaiDTO nhanVat) => NhanVat = nhanVat;

    public NhanVatCongKhaiDTO NhanVat { get; }

    public string MoTaNgan => string.Join(" · ",
        new[] { NhanVat.NgheNghiep, NhanVat.Tuoi is int tuoi ? $"{tuoi} tuổi" : null }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

    public bool CoTheThamVan => !NhanVat.LaNanNhan;

    public bool HienThaiDo => CoTheThamVan && NhanVat.DaThamVan;
}

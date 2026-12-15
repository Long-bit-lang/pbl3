namespace HoSoMat.GUI.ViewModels;

// Tham số truyền qua IDieuHuong.DiToiAsync<TViewModel>(thamSo), nhận ở KhiMoAsync(object? thamSo):
//   HienTruong, SoTay, KetLuan, KetQua : int maLuotChoi
//   ThamVan                            : ThamSoThamVan
//   QuanLyVuAn                         : int? mã vụ án cần mở (null = không mở vụ án nào)
//   Các màn hình còn lại               : không có tham số

/// <summary>Tham số mở màn hình thẩm vấn một nhân vật trong một lượt chơi.</summary>
public record ThamSoThamVan(int MaLuotChoi, int MaNhanVat);

using HoSoMat.DTO;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Manh mối trong sổ tay gộp theo loại.</summary>
public sealed record SoTayNhomManhMoi(string TenNhom, IReadOnlyList<ManhMoiDaThuDTO> DsManhMoi);

/// <summary>Một gợi ý đã nhận từ trợ lý.</summary>
public sealed record SoTayGoiY(int SoThuTu, string NoiDung, bool LaDuPhong);

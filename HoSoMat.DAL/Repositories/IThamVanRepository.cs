using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

/// <summary>Phiên thẩm vấn và tin nhắn.</summary>
public interface IThamVanRepository
{
    /// <summary>Kèm NhanVat, LuotChoi.</summary>
    Task<PhienThamVan?> LayPhienAsync(int maPhien, CancellationToken ct = default);
    /// <summary>Phiên mới nhất của nhân vật trong lượt chơi (kèm NhanVat).</summary>
    Task<PhienThamVan?> LayPhienMoiNhatAsync(int maLuotChoi, int maNhanVat, CancellationToken ct = default);
    /// <summary>Tin nhắn của phiên theo thứ tự thời gian, kèm ManhMoiDinhKem. soLuongGanNhat: chỉ lấy N tin cuối.</summary>
    Task<List<TinNhan>> LayTinNhanAsync(int maPhien, int? soLuongGanNhat = null, CancellationToken ct = default);
    /// <summary>N tin nhắn gần nhất với nhân vật trong lượt chơi (mọi phiên), theo thứ tự thời gian, kèm ManhMoiDinhKem.</summary>
    Task<List<TinNhan>> LayTinNhanGanNhatAsync(int maLuotChoi, int maNhanVat, int soLuong, CancellationToken ct = default);
    /// <summary>Số câu hỏi (tin nhắn NguoiChoi) trong lượt chơi.</summary>
    Task<int> DemCauHoiAsync(int maLuotChoi, CancellationToken ct = default);
    /// <summary>Mã các nhân vật đã được hỏi ít nhất một câu trong lượt chơi.</summary>
    Task<List<int>> LayNhanVatDaThamVanAsync(int maLuotChoi, CancellationToken ct = default);
}

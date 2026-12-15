using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

public interface ILuotChoiRepository
{
    /// <summary>Kèm VuAn.</summary>
    Task<LuotChoi?> LayTheoIdAsync(int maLuotChoi, CancellationToken ct = default);
    /// <summary>Lượt chơi đang ở trạng thái DangChoi của tài khoản với vụ án (kèm VuAn).</summary>
    Task<LuotChoi?> LayDangChoiAsync(int maTaiKhoan, int maVuAn, CancellationToken ct = default);
    /// <summary>Kèm VuAn; mới nhất trước.</summary>
    Task<List<LuotChoi>> LayTheoTaiKhoanAsync(int maTaiKhoan, CancellationToken ct = default);

    /// <summary>Kèm ManhMoi (DiaDiem, NhanVatNguon); sắp theo ThoiGian.</summary>
    Task<List<ManhMoiDaThu>> LayManhMoiDaThuAsync(int maLuotChoi, CancellationToken ct = default);
    Task<HashSet<int>> LayMaManhMoiDaThuAsync(int maLuotChoi, CancellationToken ct = default);
    Task<bool> DaThuManhMoiAsync(int maLuotChoi, int maManhMoi, CancellationToken ct = default);

    Task<ThaiDoNPC?> LayThaiDoAsync(int maLuotChoi, int maNhanVat, CancellationToken ct = default);
    Task<List<ThaiDoNPC>> LayTatCaThaiDoAsync(int maLuotChoi, CancellationToken ct = default);

    /// <summary>Kèm NhanVatBiBuocToi.</summary>
    Task<KetLuan?> LayKetLuanAsync(int maLuotChoi, CancellationToken ct = default);

    /// <summary>
    /// Tăng SoGoiYDaDung thêm 1 nếu lượt chơi còn DangChoi và SoGoiYDaDung vẫn bằng <paramref name="soGoiYHienTai"/>
    /// (so khớp rồi ghi trong một lệnh UPDATE, thực thi ngay). false: yêu cầu khác đã tăng trước hoặc lượt chơi
    /// đã kết thúc – hai yêu cầu gợi ý cùng lúc không thể cùng được tính.
    /// </summary>
    Task<bool> TangSoGoiYAsync(int maLuotChoi, byte soGoiYHienTai, CancellationToken ct = default);

    /// <summary>Các gợi ý đã nhận của lượt chơi, theo cấp độ tăng dần.</summary>
    Task<List<GoiYDaNhan>> LayGoiYDaNhanAsync(int maLuotChoi, CancellationToken ct = default);

    /// <summary>
    /// Kết thúc lượt chơi (Thang/Thua/Bo) bằng một lệnh UPDATE có điều kiện, thực thi ngay: chỉ ghi khi lượt còn
    /// DangChoi. false: yêu cầu khác (kết luận hoặc bỏ cuộc từ thẻ khác) vừa kết thúc lượt – không ghi đè kết quả đó.
    /// </summary>
    Task<bool> KetThucAsync(int maLuotChoi, string trangThai, DateTime ketThuc, int? diem,
        CancellationToken ct = default);
}

using HoSoMat.DTO;

namespace HoSoMat.BLL.Abstractions;

/// <summary>
/// Ngữ cảnh của một lần chạy agent: công cụ chỉ thao tác được trên lượt chơi/nhân vật trong ngữ cảnh này.
/// BLL luôn kiểm tra MaTaiKhoan là chủ của MaLuotChoi.
/// </summary>
public sealed record NguCanhCongCu(
    int MaTaiKhoan,
    int MaLuotChoi,
    int? MaNhanVat = null,
    int? MaPhien = null,
    int? MaManhMoiDinhKem = null);

/// <summary>
/// Nghiệp vụ phục vụ các công cụ (tool) của agent. Mọi luật (điều kiện tiết lộ, giới hạn thái độ...)
/// được kiểm tra ở đây; công cụ chỉ chuyển tham số của mô hình xuống và trả kết quả lên.
/// Vi phạm quyền: ném KhongDuQuyenException; vi phạm luật: ném NghiepVuException.
/// </summary>
public interface IDieuTraService
{
    // ----- Agent nghi phạm -----
    /// <summary>Hồ sơ công khai + thái độ + chủ đề nhạy cảm + 20 tin nhắn gần nhất (để ghép prompt).</summary>
    Task<HoSoNpcDTO> LayHoSoNpcAsync(NguCanhCongCu nguCanh, CancellationToken ct = default);

    /// <summary>
    /// tra_cuu_ky_uc: ký ức của nhân vật khớp chủ đề. Ký ức có MaManhMoiDieuKien chỉ trả về khi manh mối
    /// đó đã nằm trong ManhMoiDaThu. Không khớp chủ đề nào: trả về mọi ký ức được phép.
    /// </summary>
    Task<List<KyUcTruyCapDTO>> TraCuuKyUcAsync(NguCanhCongCu nguCanh, string chuDe, CancellationToken ct = default);

    /// <summary>xem_bang_chung: manh mối đính kèm trong tin nhắn hiện tại; null nếu không có.</summary>
    Task<BangChungDTO?> XemBangChungAsync(NguCanhCongCu nguCanh, CancellationToken ct = default);

    /// <summary>
    /// tiet_lo_manh_moi: chỉ chấp nhận nếu manh mối có MaNhanVatNguon là nhân vật này và điều kiện mở khóa
    /// đã thỏa (<see cref="DuocPhepTietLoAsync"/>); ghi ManhMoiDaThu với NguonThu = ThamVan.
    /// Không ném lỗi khi bị từ chối – trả về ThanhCong = false kèm lý do.
    /// </summary>
    Task<KetQuaTietLoDTO> TietLoManhMoiAsync(NguCanhCongCu nguCanh, int maManhMoi, CancellationToken ct = default);

    /// <summary>
    /// Điều kiện tiết lộ manh mối lời khai của nhân vật: người chơi đã có manh mối mở khóa một bí mật
    /// (BiMat.MaManhMoiMoKhoa) hoặc điều kiện một ký ức thật (KyUc.MaManhMoiDieuKien) của nhân vật,
    /// hoặc độ tin tưởng ≥ LuatChoi.NguongTinTuongTietLo.
    /// </summary>
    Task<bool> DuocPhepTietLoAsync(int maLuotChoi, int maNhanVat, int maManhMoi, CancellationToken ct = default);

    /// <summary>Manh mối lời khai của nhân vật hiện đủ điều kiện tiết lộ nhưng người chơi chưa có.</summary>
    Task<List<ManhMoiCoTheKhaiDTO>> LayManhMoiCoTheKhaiAsync(NguCanhCongCu nguCanh, CancellationToken ct = default);

    /// <summary>cap_nhat_thai_do: cộng dồn (mỗi tham số −10..10) vào ThaiDoNPC, giới hạn 0–100.</summary>
    Task<ThaiDoDTO> CapNhatThaiDoAsync(NguCanhCongCu nguCanh, int tinTuong, int cangThang, string lyDo, CancellationToken ct = default);

    // ----- Agent trợ lý -----
    Task<HoSoTroLyDTO> LayHoSoTroLyAsync(NguCanhCongCu nguCanh, CancellationToken ct = default);
    /// <summary>xem_so_tay: manh mối đã thu, nhân vật đã thẩm vấn, số câu hỏi.</summary>
    Task<SoTayDTO> XemSoTayAsync(NguCanhCongCu nguCanh, CancellationToken ct = default);
    /// <summary>xem_manh_moi_con_thieu: chỉ SỐ LƯỢNG và LOẠI manh mối bắt buộc còn thiếu.</summary>
    Task<ManhMoiConThieuDTO> XemManhMoiConThieuAsync(NguCanhCongCu nguCanh, CancellationToken ct = default);

    // ----- Agent thẩm phán -----
    /// <summary>doc_ho_so_ket_luan: chỉ đọc được khi lượt chơi đã có KetLuan.</summary>
    Task<HoSoKetLuanDTO> DocHoSoKetLuanAsync(NguCanhCongCu nguCanh, CancellationToken ct = default);
    /// <summary>luu_danh_gia: lưu DiemLapLuan (0–100) và NhanXetAI vào KetLuan.</summary>
    Task LuuDanhGiaAsync(NguCanhCongCu nguCanh, int diem, string nhanXet, CancellationToken ct = default);
}

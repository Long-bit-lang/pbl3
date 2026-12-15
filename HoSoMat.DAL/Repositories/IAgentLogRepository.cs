using HoSoMat.DAL.Entities;
using HoSoMat.DTO;

namespace HoSoMat.DAL.Repositories;

public interface IAgentLogRepository
{
    /// <summary>
    /// Còn lượt gọi AI hôm nay không (BatAI = 1 và số lượt gọi mô hình trong ngày &lt; SoLuotToiDaMoiNgay).
    /// Trên SQL Server gọi thủ tục sp_KiemTraHanMucAI; với CSDL khác (kiểm thử) tính bằng LINQ.
    /// </summary>
    Task<bool> ConLuotAsync(int maTaiKhoan, string loaiAgent, CancellationToken ct = default);
    /// <summary>Số lượt gọi mô hình (TenTool IS NULL) của tài khoản với loại agent trong ngày hôm nay.</summary>
    Task<int> DemLuotGoiMoHinhHomNayAsync(int maTaiKhoan, string loaiAgent, CancellationToken ct = default);
    /// <summary>Lọc nhật ký, mới nhất trước, kèm TaiKhoan.</summary>
    Task<List<AgentLog>> TimKiemAsync(BoLocAgentLogDTO boLoc, CancellationToken ct = default);
    /// <summary>Thống kê theo ngày trong khoảng [tuNgay, denNgay] (theo ngày, bao gồm hai đầu).</summary>
    Task<List<ThongKeNgayDTO>> ThongKeTheoNgayAsync(DateTime tuNgay, DateTime denNgay, CancellationToken ct = default);
}

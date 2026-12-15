using HoSoMat.DTO;

namespace HoSoMat.BLL.Abstractions;

/// <summary>Dịch vụ hệ thống cho tầng AI: đọc cấu hình model, ghi nhật ký AgentLog, kiểm tra hạn mức.</summary>
public interface INhatKyAgentService
{
    /// <summary>Cấu hình của loại agent; nếu CSDL chưa có thì trả về cấu hình mặc định (Ollama, qwen3:8b).</summary>
    Task<CauHinhAIDTO> LayCauHinhAsync(string loaiAgent, CancellationToken ct = default);

    /// <summary>Ghi một dòng AgentLog (DauVao/KetQua tự lược bớt nếu quá dài). Không bao giờ ném lỗi ra ngoài.</summary>
    Task GhiAsync(GhiNhatKyDTO log, CancellationToken ct = default);

    /// <summary>BatAI = 1 và chưa vượt SoLuotToiDaMoiNgay trong ngày (thủ tục sp_KiemTraHanMucAI).</summary>
    Task<bool> ConLuotAsync(int maTaiKhoan, string loaiAgent, CancellationToken ct = default);
}

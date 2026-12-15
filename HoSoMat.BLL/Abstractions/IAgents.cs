using HoSoMat.DTO;

namespace HoSoMat.BLL.Abstractions;

// Interface của các agent do tầng nghiệp vụ khai báo (Dependency Inversion):
// BLL chỉ biết các interface này, tầng AI (HoSoMat.AI) hiện thực chúng.
// Khi agent lỗi (mất kết nối, quá thời gian, mô hình từ chối...) hiện thực ném ngoại lệ,
// BLL bắt lại và chuyển sang chế độ dự phòng.

/// <summary>Yêu cầu trả lời một câu hỏi của thám tử. Tin nhắn của người chơi đã được lưu trước khi gọi.</summary>
public sealed record YeuCauNpc(
    int MaTaiKhoan,
    int MaLuotChoi,
    int MaNhanVat,
    int MaPhien,
    string CauHoi,
    int? MaManhMoiDinhKem);

/// <summary>Agent nghi phạm: nhập vai nhân vật, chỉ biết sự thật qua công cụ.</summary>
public interface INpcAgent
{
    /// <param name="tienTrinh">Nhận toàn bộ nội dung câu trả lời hiện có (tích lũy) mỗi khi có chữ mới – dùng cho hiệu ứng gõ chữ.</param>
    /// <returns>PhanHoiNpcDTO với NoiDung đã điền; BLL tự bổ sung thái độ và manh mối mới.</returns>
    Task<PhanHoiNpcDTO> TraLoiAsync(YeuCauNpc yeuCau, IProgress<string>? tienTrinh = null, CancellationToken ct = default);
}

/// <summary>Agent trợ lý thám tử: gợi ý mức độ tăng dần, không nói thẳng đáp án.</summary>
public interface IAssistantAgent
{
    /// <param name="capDo">1..3 – mức độ chi tiết của gợi ý.</param>
    Task<string> GoiYAsync(int maTaiKhoan, int maLuotChoi, int capDo, CancellationToken ct = default);
}

/// <summary>Agent thẩm phán: chấm chất lượng lập luận (0–100) qua công cụ luu_danh_gia.</summary>
public interface IJudgeAgent
{
    /// <remarks>KetLuan của lượt chơi phải được lưu trước khi gọi (để công cụ doc_ho_so_ket_luan đọc được).</remarks>
    Task<DanhGiaDTO> ChamLapLuanAsync(int maTaiKhoan, int maLuotChoi, CancellationToken ct = default);
}

/// <summary>Agent biên kịch: sinh vụ án mới theo JSON Schema (structured output).</summary>
public interface ICaseWriterAgent
{
    Task<VuAnNhapDTO> SinhBanNhapAsync(int maTaiKhoan, YeuCauSinhVuAnDTO yeuCau, CancellationToken ct = default);
}

/// <summary>Kiểm tra kết nối tới nhà cung cấp mô hình (dùng ở màn hình Cấu hình AI).</summary>
public interface IKiemTraKetNoiAI
{
    Task<KetQuaKetNoiAIDTO> KiemTraAsync(string nhaCungCap, string model, CancellationToken ct = default);
}

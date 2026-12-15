namespace HoSoMat.DTO;

/// <summary>Cấu hình AI cho một loại agent (bảng CauHinhAI).</summary>
public class CauHinhAIDTO
{
    public int MaCauHinh { get; set; }
    public string LoaiAgent { get; set; } = "";
    /// <summary>Ollama (mặc định, cục bộ, miễn phí) hoặc Claude (tùy chọn, tính phí).</summary>
    public string NhaCungCap { get; set; } = NhaCungCapAI.Ollama;
    public string Model { get; set; } = MacDinhAI.ModelOllama;
    public int MaxTokens { get; set; } = 1024;
    public int SoLuotToiDaMoiNgay { get; set; } = 200;
    /// <summary>Thời gian chờ tối đa một lần chạy agent (giây).</summary>
    public int ThoiGianChoGiay { get; set; } = 60;
    public bool BatAI { get; set; } = true;
    public DateTime NgayCapNhat { get; set; }
}

public class AgentLogDTO
{
    public long MaLog { get; set; }
    public string LoaiAgent { get; set; } = "";
    public int MaTaiKhoan { get; set; }
    public string TenDangNhap { get; set; } = "";
    public int? MaLuotChoi { get; set; }
    public string Model { get; set; } = "";
    /// <summary>null: lượt gọi mô hình; khác null: lượt gọi công cụ.</summary>
    public string? TenTool { get; set; }
    public string? DauVao { get; set; }
    public string? KetQua { get; set; }
    public int? TokenVao { get; set; }
    public int? TokenRa { get; set; }
    public int? ThoiGianMs { get; set; }
    public bool CoLoi { get; set; }
    public DateTime ThoiDiem { get; set; }
}

public class BoLocAgentLogDTO
{
    public DateTime? TuNgay { get; set; }
    public DateTime? DenNgay { get; set; }
    public string? LoaiAgent { get; set; }
    public bool ChiLoi { get; set; }
    /// <summary>Tìm trong TenTool, Model, DauVao, KetQua.</summary>
    public string? TuKhoa { get; set; }
    public int SoDongToiDa { get; set; } = 500;
}

/// <summary>Thống kê lượt gọi AI theo ngày.</summary>
public class ThongKeNgayDTO
{
    public DateTime Ngay { get; set; }
    /// <summary>Số lượt gọi mô hình (TenTool = null).</summary>
    public int SoLuotGoiMoHinh { get; set; }
    public int SoLuotGoiTool { get; set; }
    public long TongTokenVao { get; set; }
    public long TongTokenRa { get; set; }
    public int SoLoi { get; set; }
    /// <summary>Tỉ lệ lỗi trên tổng số dòng nhật ký trong ngày (0–1).</summary>
    public double TiLeLoi { get; set; }
}

public class KetQuaKetNoiAIDTO
{
    public bool ThanhCong { get; set; }
    public string ThongDiep { get; set; } = "";
    /// <summary>Các model có sẵn (Ollama: danh sách đã tải về máy).</summary>
    public List<string> DanhSachModel { get; set; } = new();
}

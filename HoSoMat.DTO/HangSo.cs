namespace HoSoMat.DTO;

/// <summary>Tên vai trò (khớp cột VaiTro.TenVaiTro).</summary>
public static class VaiTroTen
{
    public const string NguoiChoi = "NguoiChoi";
    public const string BienKich = "BienKich";
    public const string QuanTri = "QuanTri";
    public static readonly IReadOnlyList<string> TatCa = new[] { NguoiChoi, BienKich, QuanTri };
}

/// <summary>Trạng thái xuất bản của vụ án (VuAn.TrangThai).</summary>
public static class TrangThaiVuAn
{
    public const string Nhap = "Nhap";
    public const string XuatBan = "XuatBan";
    public const string An = "An";
    public static readonly IReadOnlyList<string> TatCa = new[] { Nhap, XuatBan, An };
}

/// <summary>Trạng thái lượt chơi (LuotChoi.TrangThai).</summary>
public static class TrangThaiLuotChoi
{
    public const string DangChoi = "DangChoi";
    public const string Thang = "Thang";
    public const string Thua = "Thua";
    public const string Bo = "Bo";
}

/// <summary>Loại manh mối (ManhMoi.Loai).</summary>
public static class LoaiManhMoi
{
    public const string VatChung = "VatChung";
    public const string LoiKhai = "LoiKhai";
    public const string TaiLieu = "TaiLieu";
    public static readonly IReadOnlyList<string> TatCa = new[] { VatChung, LoiKhai, TaiLieu };
}

/// <summary>Cách người chơi có được manh mối (ManhMoiDaThu.NguonThu).</summary>
public static class NguonThuManhMoi
{
    public const string KhamPha = "KhamPha";
    public const string ThamVan = "ThamVan";
    public const string GoiY = "GoiY";
}

/// <summary>Bên gửi tin nhắn (TinNhan.NguoiGui).</summary>
public static class NguoiGuiTinNhan
{
    public const string NguoiChoi = "NguoiChoi";
    public const string NPC = "NPC";
}

/// <summary>Tình huống của câu trả lời dự phòng (CauTraLoiDuPhong.TinhHuong).</summary>
public static class TinhHuongDuPhong
{
    public const string ChaoHoi = "ChaoHoi";
    public const string KhongBiet = "KhongBiet";
    public const string TucGian = "TucGian";
    public const string MatKetNoi = "MatKetNoi";
}

/// <summary>Trạng thái duyệt bản nháp (BanNhapVuAn.TrangThai).</summary>
public static class TrangThaiBanNhap
{
    public const string ChoDuyet = "ChoDuyet";
    public const string DaDuyet = "DaDuyet";
    public const string TuChoi = "TuChoi";
}

/// <summary>Loại agent (CauHinhAI.LoaiAgent, AgentLog.LoaiAgent).</summary>
public static class LoaiAgent
{
    public const string NPC = "NPC";
    public const string TroLy = "TroLy";
    public const string ThamPhan = "ThamPhan";
    public const string BienKich = "BienKich";
    public static readonly IReadOnlyList<string> TatCa = new[] { NPC, TroLy, ThamPhan, BienKich };
}

/// <summary>Nhà cung cấp mô hình ngôn ngữ (CauHinhAI.NhaCungCap).</summary>
public static class NhaCungCapAI
{
    /// <summary>Mô hình mở chạy cục bộ qua Ollama – mặc định, không mất phí.</summary>
    public const string Ollama = "Ollama";
    /// <summary>Claude API của Anthropic – tùy chọn, tính phí theo token, cần ANTHROPIC_API_KEY.</summary>
    public const string Claude = "Claude";
    public static readonly IReadOnlyList<string> TatCa = new[] { Ollama, Claude };
}

/// <summary>Trạng thái vụ án đối với người chơi hiện tại (hiển thị ở sảnh).</summary>
public static class TrangThaiCuaNguoiChoi
{
    public const string ChuaChoi = "ChuaChoi";
    public const string DangChoi = "DangChoi";
    public const string DaPha = "DaPha";
    public const string ThatBai = "ThatBai";
}

/// <summary>Giá trị mặc định khi kết nối mô hình AI.</summary>
public static class MacDinhAI
{
    public const string OllamaUrl = "http://localhost:11434";
    public const string ModelOllama = "qwen3:8b";
    /// <summary>Gợi ý model Claude rẻ cho agent được gọi nhiều (nghi phạm, trợ lý).</summary>
    public const string ModelClaudeGoiNhieu = "claude-haiku-5-5";
    /// <summary>Gợi ý model Claude mạnh cho agent cần suy luận (thẩm phán, biên kịch).</summary>
    public const string ModelClaudeManh = "claude-opus-5-5";
    /// <summary>Claude tính cả phần suy nghĩ (thinking) vào max_tokens nên cần mức tối thiểu.</summary>
    public const int SoTokenToiThieuClaude = 4096;
    public const string BienMoiTruongKhoaClaude = "ANTHROPIC_API_KEY";
}

/// <summary>Các hằng số luật chơi – mọi luật thắng/thua do mã nguồn quyết định.</summary>
public static class LuatChoi
{
    public const int SoGoiYToiDa = 3;
    /// <summary>Độ tin tưởng tối thiểu để nhân vật tự khai manh mối lời khai của mình.</summary>
    public const int NguongTinTuongTietLo = 60;
    public const int DoDaiLapLuanToiThieu = 30;
    /// <summary>Độ dài tối đa của lập luận kết luận, để hồ sơ gửi agent thẩm phán không quá lớn.</summary>
    public const int DoDaiLapLuanToiDa = 4000;
    public const int DoDaiCauHoiToiDa = 1000;
    /// <summary>Số câu hỏi tối đa của một lượt chơi (mọi nhân vật cộng lại), để lịch sử thẩm vấn không phình mãi.</summary>
    public const int SoCauHoiMoiLuotToiDa = 300;
    /// <summary>Độ dài tối đa của ghi chú riêng trong sổ tay (mỗi lượt chơi).</summary>
    public const int DoDaiGhiChuToiDa = 10000;
    public const int SoLanSaiMatKhauToiDa = 5;
    public const int SoPhutKhoaTaiKhoan = 15;
    /// <summary>
    /// Số lần thử đổi email tối đa của một tài khoản trong <see cref="SoPhutDemDoiEmail"/> phút, tính cả lần bị từ chối
    /// vì trùng: câu báo trùng cho biết địa chỉ đó đã có tài khoản, nên trang hồ sơ không được thành chỗ dò email.
    /// </summary>
    public const int SoLanDoiEmailToiDa = 5;
    public const int SoPhutDemDoiEmail = 60;
    /// <summary>Số tin nhắn gần nhất đưa vào ngữ cảnh của agent nghi phạm.</summary>
    public const int SoTinNhanLichSu = 20;
    /// <summary>Số tin nhắn gần nhất hiện khi mở (lại) một cuộc thẩm vấn, để trang không tải cả lịch sử dài.</summary>
    public const int SoTinNhanHienThiToiDa = 200;
    /// <summary>Độ căng thẳng tăng thêm khi bị đối chất bằng bằng chứng liên quan.</summary>
    public const int TangCangThangKhiDoiChat = 15;
    /// <summary>Vòng lặp agent tối đa 6 lượt gọi công cụ.</summary>
    public const int SoVongAgentToiDa = 6;

    // Công thức điểm: 500×(đúng hung thủ) + 200×(đủ manh mối bắt buộc) + 3×DiemLapLuan
    //                 − 50×SoGoiYDaDung − min(2×max(0, số phút chơi − 30), 200), không nhỏ hơn 0.
    public const int DiemDungHungThu = 500;
    public const int DiemDuManhMoi = 200;
    public const int HeSoDiemLapLuan = 3;
    public const int PhatMoiGoiY = 50;
    public const int PhatMoiPhut = 2;
    public const int SoPhutKhongPhat = 30;
    /// <summary>Mức trừ điểm tối đa vì thời gian (để lượt "Tiếp tục" sau nhiều ngày không mất hết điểm).</summary>
    public const int PhatThoiGianToiDa = 200;
}

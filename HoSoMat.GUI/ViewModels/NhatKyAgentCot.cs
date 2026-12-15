namespace HoSoMat.GUI.ViewModels;

/// <summary>Một ngày trên hai biểu đồ cột: chiều cao đã tính theo tỉ lệ (pixel), nhãn và chú giải khi rê chuột.</summary>
public sealed record NhatKyAgentCot(
    string NhanNgay,
    double CaoLuot, string NhanLuot, string GoiYLuot,
    double CaoToken, string NhanToken, string GoiYToken);

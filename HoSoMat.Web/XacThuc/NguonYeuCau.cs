using System.Net;
using System.Net.Sockets;

namespace HoSoMat.Web.XacThuc;

/// <summary>Nhận diện nơi gửi yêu cầu, cho giới hạn số yêu cầu và khóa tạm đăng nhập.</summary>
public static class NguonYeuCau
{
    /// <summary>
    /// IPv4 theo từng địa chỉ; IPv6 theo khối /64, vì một máy hay một hộ gia đình thường được cấp cả khối và đổi địa
    /// chỉ trong khối thì không được tính là nguồn mới. Chạy sau UseForwardedHeaders nên là IP thật của người dùng.
    /// </summary>
    public static string Khoa(IPAddress? diaChi)
    {
        if (diaChi is null)
            return "khong-ro";
        if (diaChi.IsIPv4MappedToIPv6)
            diaChi = diaChi.MapToIPv4();
        return diaChi.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(diaChi.GetAddressBytes(), 0, 8) + "/64"
            : diaChi.ToString();
    }

    /// <summary>Yêu cầu từ chính máy chủ (hoặc từ máy kiểm thử, không có địa chỉ).</summary>
    public static bool LaMayNay(IPAddress? diaChi)
        => diaChi is null || IPAddress.IsLoopback(diaChi.IsIPv4MappedToIPv6 ? diaChi.MapToIPv4() : diaChi);
}

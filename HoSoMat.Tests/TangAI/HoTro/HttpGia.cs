using System.Net;
using System.Text;

namespace HoSoMat.Tests.TangAI.HoTro;

/// <summary>Một yêu cầu HTTP mà máy chủ giả đã nhận (đọc sẵn thân yêu cầu vì HttpClient sẽ hủy nội dung sau khi gửi).</summary>
internal sealed record YeuCauDaNhan(HttpMethod PhuongThuc, Uri DiaChi, string? Than, Dictionary<string, string> Header);

/// <summary>Máy chủ HTTP giả: không mở kết nối mạng nào, chỉ ghi lại yêu cầu và trả phản hồi định sẵn.</summary>
internal sealed class HttpGia : HttpMessageHandler
{
    public HttpGia()
    {
    }

    public HttpGia(Func<HttpResponseMessage> phanHoi) => XuLy = _ => phanHoi();

    public Func<YeuCauDaNhan, HttpResponseMessage> XuLy { get; set; } =
        _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };

    public List<YeuCauDaNhan> DaNhan { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var than = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var header = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        var daNhan = new YeuCauDaNhan(request.Method, request.RequestUri!, than, header);
        DaNhan.Add(daNhan);
        return XuLy(daNhan);
    }

    public static HttpResponseMessage Json(string json, HttpStatusCode ma = HttpStatusCode.OK)
    {
        var phanHoi = new HttpResponseMessage(ma) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        // Bảo SDK đừng tự thử lại (kiểm thử phải nhanh và xác định)
        phanHoi.Headers.TryAddWithoutValidation("x-should-retry", "false");
        return phanHoi;
    }

    /// <summary>Phản hồi NDJSON của Ollama: mỗi phần tử là một dòng.</summary>
    public static HttpResponseMessage Ndjson(params string[] cacDong) => Json(string.Join("\n", cacDong) + "\n");
}

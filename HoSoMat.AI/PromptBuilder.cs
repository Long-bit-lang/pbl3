using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using HoSoMat.AI.Agents;
using HoSoMat.DTO;

namespace HoSoMat.AI;

/// <summary>
/// Ghép system prompt từ mẫu lưu ngoài mã nguồn (thư mục Prompts cạnh tệp chạy – sửa prompt không cần biên dịch lại)
/// và dữ liệu trong CSDL. Mẫu dùng biến dạng {TenBien}; biến không có giá trị được giữ nguyên.
/// </summary>
public class PromptBuilder
{
    public const string TepNpc = "npc.txt";
    public const string TepTroLy = "troly.txt";
    public const string TepThamPhan = "thamphan.txt";
    public const string TepBienKich = "bienkich.txt";

    private static readonly Regex BienTrongMau = new(@"\{(\w+)\}", RegexOptions.Compiled);

    private readonly string _thuMuc;
    private readonly ConcurrentDictionary<string, string> _mauDaDoc = new(); // bộ nhớ đệm: đọc tệp một lần

    /// <summary>Đọc mẫu từ thư mục "Prompts" cạnh tệp chạy của ứng dụng.</summary>
    public PromptBuilder() : this(Path.Combine(AppContext.BaseDirectory, "Prompts")) { }

    /// <summary>Đọc mẫu từ thư mục chỉ định (dùng khi kiểm thử).</summary>
    public PromptBuilder(string thuMucPrompt)
    {
        _thuMuc = string.IsNullOrWhiteSpace(thuMucPrompt)
            ? throw new ArgumentException("Thiếu thư mục prompt.", nameof(thuMucPrompt))
            : thuMucPrompt;
    }

    /// <summary>
    /// Prompt agent nghi phạm: phần quy tắc cố định đặt trước (tận dụng prompt caching), sau đó hồ sơ nhân vật,
    /// cuối cùng là thái độ hiện tại (thay đổi theo từng lượt). Chỉ chứa thông tin công khai – sự thật nằm trong CSDL.
    /// </summary>
    public virtual string TaoPromptNpc(HoSoNpcDTO hoSo)
    {
        ArgumentNullException.ThrowIfNull(hoSo);
        var chuDeNhayCam = (hoSo.ChuDeNhayCam ?? new())
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct()
            .ToList();

        return ThayThe(DocMau(TepNpc), new Dictionary<string, string>
        {
            ["HoTen"] = hoSo.HoTen ?? "",
            ["Tuoi"] = hoSo.Tuoi is int tuoi && tuoi > 0 ? $"{tuoi} tuổi" : "không rõ tuổi",
            ["NgheNghiep"] = HoacMacDinh(hoSo.NgheNghiep, "không rõ nghề nghiệp"),
            ["QuanHeNanNhan"] = HoacMacDinh(hoSo.QuanHeNanNhan, "không rõ"),
            ["TinhCach"] = HoacMacDinh(hoSo.TinhCach, "bình thường"),
            ["CachNoiChuyen"] = HoacMacDinh(hoSo.CachNoiChuyen, "Xưng 'tôi', gọi người đối diện là 'thám tử'"),
            ["DanhSachChuDeNhayCam"] = chuDeNhayCam.Count == 0 ? "(không có)" : string.Join("; ", chuDeNhayCam),
            ["TenVuAn"] = hoSo.TenVuAn ?? "",
            ["BoiCanh"] = hoSo.BoiCanh ?? "",
            ["DoTinTuong"] = hoSo.DoTinTuong.ToString(),
            ["DoCangThang"] = hoSo.DoCangThang.ToString(),
            ["MoTaThaiDo"] = MoTaThaiDo(hoSo.DoTinTuong, hoSo.DoCangThang),
        });
    }

    /// <summary>Prompt agent trợ lý; <paramref name="capDo"/> 1..3 quyết định mức chi tiết của gợi ý.</summary>
    public virtual string TaoPromptTroLy(HoSoTroLyDTO hoSo, int capDo)
    {
        ArgumentNullException.ThrowIfNull(hoSo);
        return ThayThe(DocMau(TepTroLy), new Dictionary<string, string>
        {
            ["TenVuAn"] = hoSo.TenVuAn ?? "",
            ["TomTat"] = hoSo.TomTat ?? "",
            ["BoiCanh"] = hoSo.BoiCanh ?? "",
            ["CapDo"] = Math.Clamp(capDo, 1, LuatChoi.SoGoiYToiDa).ToString(),
            ["SoGoiYDaDung"] = hoSo.SoGoiYDaDung.ToString(),
        });
    }

    /// <summary>Prompt agent thẩm phán (không có biến – dữ liệu được đọc qua công cụ doc_ho_so_ket_luan).</summary>
    public virtual string TaoPromptThamPhan() => DocMau(TepThamPhan);

    /// <summary>Prompt agent biên kịch (yêu cầu cụ thể được gửi trong tin nhắn người dùng).</summary>
    public virtual string TaoPromptBienKich() => DocMau(TepBienKich);

    /// <summary>Mô tả thái độ bằng lời – mô hình nhỏ hiểu lời mô tả tốt hơn con số.</summary>
    public static string MoTaThaiDo(int doTinTuong, int doCangThang)
    {
        var tinTuong = doTinTuong switch
        {
            >= 70 => "khá tin tưởng thám tử, sẵn lòng chia sẻ",
            >= 40 => "còn dè dặt với thám tử",
            _ => "nghi ngờ và đề phòng thám tử",
        };
        var cangThang = doCangThang switch
        {
            >= 70 => "rất căng thẳng, dễ lúng túng hoặc gắt gỏng",
            >= 40 => "hơi căng thẳng",
            _ => "khá bình tĩnh",
        };
        return $"nhân vật {tinTuong}, {cangThang}.";
    }

    /// <summary>Thay các biến {TenBien} trong mẫu bằng giá trị (một lượt duy nhất; biến lạ giữ nguyên).</summary>
    public static string ThayThe(string mau, IReadOnlyDictionary<string, string> giaTri) =>
        BienTrongMau.Replace(mau, m => giaTri.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);

    /// <summary>Đọc mẫu prompt (có bộ nhớ đệm). Thiếu tệp → AgentException.</summary>
    protected string DocMau(string tenTep) =>
        _mauDaDoc.GetOrAdd(tenTep, ten =>
        {
            var duongDan = Path.Combine(_thuMuc, ten);
            if (!File.Exists(duongDan))
                throw new AgentException($"Không tìm thấy tệp prompt '{duongDan}'. Hãy kiểm tra thư mục Prompts cạnh tệp chạy.");
            // Bản sao trên Windows (core.autocrlf) đổi xuống dòng thành CRLF: chuẩn hóa để prompt như nhau trên mọi máy.
            return File.ReadAllText(duongDan, Encoding.UTF8).ReplaceLineEndings("\n").Trim();
        });

    private static string HoacMacDinh(string? giaTri, string macDinh) =>
        string.IsNullOrWhiteSpace(giaTri) ? macDinh : giaTri.Trim();
}

using System.Globalization;
using System.Text;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Tiện ích xử lý chuỗi tiếng Việt (hàm thuần, không truy cập CSDL): chuẩn hóa, bỏ dấu, tách từ, lọc từ dừng.
/// Dùng để so khớp chủ đề ký ức (công cụ tra_cuu_ky_uc) và chấm điểm lập luận dự phòng khi agent thẩm phán lỗi.
/// </summary>
public static class XuLyChuoi
{
    /// <summary>
    /// Từ dừng: hư từ, đại từ xưng hô, từ để hỏi... xuất hiện khắp nơi nên không giúp phân biệt chủ đề.
    /// Cố ý GIỮ LẠI các từ chỉ thời gian/nơi chốn như "tối", "qua", "lúc", "đâu", "sau", "lên" vì chúng là
    /// trọng tâm của lời khai ngoại phạm.
    /// </summary>
    private static readonly HashSet<string> TuDung = TaoTapTuDung(
        // hư từ, liên từ, giới từ
        "và", "với", "của", "cho", "là", "thì", "mà", "như", "để", "khi", "nếu", "vì", "nên", "do", "tại",
        "bởi", "rằng", "hay", "hoặc", "nhưng", "trong", "ngoài", "trên", "dưới", "từ", "đến", "tới",
        "vào", "ra", "về", "cùng",
        // phó từ, trợ từ, từ lễ phép
        "có", "không", "chưa", "chẳng", "được", "bị", "đã", "đang", "sẽ", "rồi", "cũng", "vẫn", "còn",
        "nữa", "lại", "rất", "lắm", "quá", "hơi", "thật", "chỉ", "vậy", "thế", "nhé", "nhỉ", "hả", "chứ",
        "ơi", "thưa", "dạ", "vâng", "xin", "hãy", "đi",
        // từ chỉ định, số lượng, loại từ
        "này", "đó", "kia", "ấy", "đây", "các", "những", "mọi", "mỗi", "một", "cái", "chiếc",
        // từ để hỏi
        "gì", "ai", "nào", "sao", "bao", "nhiêu", "mấy",
        // đại từ xưng hô
        "tôi", "ta", "tao", "mày", "anh", "chị", "em", "ông", "bà", "cô", "ngài", "bạn", "họ", "nó",
        "chúng", "hắn",
        // động từ/danh từ chung chung hay gặp trong câu hỏi
        "biết", "nói", "kể", "hỏi", "làm", "người", "chuyện", "điều");

    /// <summary>Các từ (giữ nguyên dấu) cho biết câu là một lời chào.</summary>
    private static readonly HashSet<string> TuChao = TaoTapTuDung("chào", "hello", "alo");

    private static HashSet<string> TaoTapTuDung(params string[] tus)
        => new(tus.Select(t => t.Normalize(NormalizationForm.FormC)), StringComparer.Ordinal);

    /// <summary>Bỏ dấu tiếng Việt, kể cả đ → d, Đ → D. Ví dụ "Tối qua ở đâu" → "Toi qua o dau".</summary>
    public static string BoDau(string? vanBan)
    {
        if (string.IsNullOrEmpty(vanBan)) return "";

        // Tách chữ cái và dấu (Unicode FormD) rồi bỏ các ký tự dấu (NonSpacingMark).
        var phanRa = vanBan.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(phanRa.Length);
        foreach (var c in phanRa)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c switch { 'đ' => 'd', 'Đ' => 'D', _ => c });
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Chuẩn hóa để so sánh: Unicode NFC, chữ thường, gộp khoảng trắng thừa, bỏ khoảng trắng hai đầu.</summary>
    public static string ChuanHoa(string? vanBan)
    {
        if (string.IsNullOrWhiteSpace(vanBan)) return "";

        var s = vanBan.Normalize(NormalizationForm.FormC).ToLowerInvariant();
        var sb = new StringBuilder(s.Length);
        bool choKhoangTrang = false;
        foreach (var c in s)
        {
            if (char.IsWhiteSpace(c))
            {
                choKhoangTrang = sb.Length > 0;
                continue;
            }
            if (choKhoangTrang)
            {
                sb.Append(' ');
                choKhoangTrang = false;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Chuẩn hóa rồi tách thành các từ gồm chữ cái hoặc chữ số (dấu câu là ranh giới). Phần số và phần chữ được
    /// tách rời để "21h15" → "21", "h", "15" – nhờ vậy khớp được với "21:15" hay "21 giờ 15".
    /// </summary>
    public static List<string> TachTu(string? vanBan)
    {
        var ketQua = new List<string>();
        var s = ChuanHoa(vanBan);
        var tu = new StringBuilder();
        int loaiTruoc = 0; // 0: ranh giới, 1: chữ cái, 2: chữ số

        foreach (var c in s)
        {
            int loai = PhanLoaiKyTu(c, loaiTruoc);
            // Gặp ranh giới hoặc chuyển giữa chữ và số thì kết thúc từ đang ghép.
            if ((loai == 0 || loai != loaiTruoc) && tu.Length > 0)
            {
                ketQua.Add(tu.ToString());
                tu.Clear();
            }
            if (loai != 0) tu.Append(c);
            loaiTruoc = loai;
        }
        if (tu.Length > 0) ketQua.Add(tu.ToString());
        return ketQua;
    }

    private static int PhanLoaiKyTu(char c, int loaiTruoc)
    {
        if (char.IsLetter(c)) return 1;
        if (char.IsDigit(c)) return 2;
        // Dấu kết hợp còn sót (văn bản không ghép được về NFC) thuộc về chữ cái đứng trước.
        var nhom = CharUnicodeInfo.GetUnicodeCategory(c);
        if (nhom is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark) return loaiTruoc;
        return 0;
    }

    /// <summary>Từ dừng hoặc từ quá ngắn (một chữ cái như "ở", "à", "h") – không dùng để so khớp. Số luôn được giữ.</summary>
    public static bool LaTuDung(string? tu)
    {
        if (string.IsNullOrWhiteSpace(tu)) return true;
        var t = tu.Trim().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        if (t.Length == 1 && !char.IsDigit(t[0])) return true;
        return TuDung.Contains(t);
    }

    /// <summary>Bỏ các từ dừng khỏi danh sách từ.</summary>
    public static List<string> LocTuDung(IEnumerable<string> tus)
        => tus.Where(t => !LaTuDung(t)).ToList();

    /// <summary>
    /// Tách từ và bỏ từ dừng. Khi <paramref name="boDau"/> = true, từng từ còn lại được bỏ dấu (đ → d).
    /// Từ dừng được lọc TRƯỚC khi bỏ dấu để "tối" (buổi tối) không bị nhầm thành từ dừng "tôi".
    /// </summary>
    public static List<string> TachTuKhoa(string? vanBan, bool boDau = false)
    {
        var tus = LocTuDung(TachTu(vanBan));
        return boDau ? tus.Select(BoDau).ToList() : tus;
    }

    /// <summary>Số từ (không tính trùng) trong <paramref name="tus"/> có mặt trong <paramref name="tapTu"/>.</summary>
    public static int DemTuChung(IEnumerable<string> tus, ICollection<string> tapTu)
        => tus.Distinct().Count(tapTu.Contains);

    /// <summary>
    /// Văn bản có "nhắc tới" cụm từ hay không (không phân biệt hoa thường và dấu): ít nhất một nửa số từ khóa
    /// của cụm từ xuất hiện trong văn bản. Ví dụ lập luận "Lộc bỏ thuốc ngủ vào trà" nhắc tới
    /// manh mối "Tách trà còn cặn thuốc ngủ" (3/5 từ khóa).
    /// </summary>
    public static bool CoNhacToi(string? vanBan, string? cumTu)
    {
        var tuKhoa = TachTuKhoa(cumTu, boDau: true).Distinct().ToList();
        if (tuKhoa.Count == 0) return false;

        var tuVanBan = TachTuKhoa(vanBan, boDau: true).ToHashSet();
        int soKhop = DemTuChung(tuKhoa, tuVanBan);
        return soKhop * 2 >= tuKhoa.Count;
    }

    /// <summary>
    /// Câu có phải lời chào không ("chào", "xin chào", "hello"...). So khớp giữ dấu để "cháo", "chảo" không bị nhầm;
    /// "chao" chỉ được nhận khi cả câu gõ không dấu, "hi" chỉ khi câu không còn từ khóa nào khác (tránh "hi vọng").
    /// </summary>
    public static bool LaLoiChao(string? vanBan)
    {
        var tus = TachTu(vanBan);
        if (tus.Any(TuChao.Contains)) return true;

        var cau = ChuanHoa(vanBan);
        if (tus.Contains("chao") && BoDau(cau) == cau) return true;

        var tuKhoa = LocTuDung(tus);
        return tuKhoa.Count > 0 && tuKhoa.All(t => t == "hi");
    }

    /// <summary>Cắt ngắn chuỗi, thêm "…" ở cuối nếu dài hơn <paramref name="doDaiToiDa"/>.</summary>
    public static string CatNgan(string? vanBan, int doDaiToiDa)
    {
        if (string.IsNullOrEmpty(vanBan) || doDaiToiDa <= 0) return "";
        if (vanBan.Length <= doDaiToiDa) return vanBan;
        return doDaiToiDa == 1 ? "…" : string.Concat(vanBan.AsSpan(0, doDaiToiDa - 1), "…");
    }
}

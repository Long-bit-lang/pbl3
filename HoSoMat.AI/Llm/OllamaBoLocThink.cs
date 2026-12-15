using System.Text;

namespace HoSoMat.AI.Llm;

/// <summary>
/// Lọc bỏ khối suy nghĩ &lt;think&gt;…&lt;/think&gt; khỏi văn bản mô hình sinh ra theo từng mẩu (streaming).
/// Thẻ có thể bị cắt giữa hai mẩu (vd "&lt;thi" + "nk&gt;"), nên phần cuối của mẩu trông giống đầu một thẻ
/// được giữ lại chờ mẩu sau rồi mới quyết định. Mỗi đối tượng chỉ dùng cho một câu trả lời.
/// </summary>
internal sealed class OllamaBoLocThink
{
    private const string TheMo = "<think>";
    private const string TheDong = "</think>";

    private readonly StringBuilder _vanBan = new();
    private string _choXuLy = "";
    private bool _trongThink;
    private bool _daCoChu;

    /// <summary>Toàn bộ văn bản hiển thị (đã lọc) tính tới hiện tại.</summary>
    public string VanBan => _vanBan.ToString();

    /// <summary>Nhận một mẩu mới, trả về phần văn bản hiển thị mới (có thể rỗng).</summary>
    public string Loc(string manh)
    {
        string conLai = _choXuLy + manh;
        _choXuLy = "";
        var hienThi = new StringBuilder();

        while (conLai.Length > 0)
        {
            if (_trongThink)
            {
                int viTriDong = conLai.IndexOf(TheDong, StringComparison.Ordinal);
                if (viTriDong < 0)
                {
                    // Bỏ nội dung suy nghĩ, chỉ giữ phần cuối có thể là đầu của thẻ đóng
                    _choXuLy = PhanCuoiGiongDauThe(conLai, TheDong);
                    break;
                }
                conLai = conLai[(viTriDong + TheDong.Length)..];
                _trongThink = false;
                continue;
            }

            int viTriMo = conLai.IndexOf(TheMo, StringComparison.Ordinal);
            int viTriDongLe = conLai.IndexOf(TheDong, StringComparison.Ordinal);
            if (viTriDongLe >= 0 && (viTriMo < 0 || viTriDongLe < viTriMo))
            {
                // Thẻ đóng "lạc" (thẻ mở nằm sẵn trong prompt của một số mẫu chat): mọi chữ trước nó là suy nghĩ.
                // Phần đã gửi đi khi streaming không thu hồi được, nhưng văn bản cuối cùng sẽ bỏ chúng.
                _vanBan.Clear();
                hienThi.Clear();
                _daCoChu = false;
                conLai = conLai[(viTriDongLe + TheDong.Length)..];
                continue;
            }

            if (viTriMo < 0)
            {
                string giuLai = PhanCuoiGiongDauThe(conLai, TheMo, TheDong);
                hienThi.Append(conLai, 0, conLai.Length - giuLai.Length);
                _choXuLy = giuLai;
                break;
            }

            hienThi.Append(conLai, 0, viTriMo);
            conLai = conLai[(viTriMo + TheMo.Length)..];
            _trongThink = true;
        }

        return GhiNhan(hienThi.ToString());
    }

    /// <summary>Gọi khi luồng kết thúc: trả về phần chữ còn giữ lại (nếu hóa ra không phải thẻ).</summary>
    public string KetThuc()
    {
        string conLai = _choXuLy;
        _choXuLy = "";
        // Đang ở trong khối think chưa đóng (vd bị cắt do hết token) thì phần còn lại vẫn là suy nghĩ
        return _trongThink ? "" : GhiNhan(conLai);
    }

    /// <summary>Bỏ khoảng trắng ở đầu câu trả lời (thường còn sót sau khối think) rồi cộng vào văn bản.</summary>
    private string GhiNhan(string doan)
    {
        if (!_daCoChu)
        {
            doan = doan.TrimStart();
            _daCoChu = doan.Length > 0;
        }
        _vanBan.Append(doan);
        return doan;
    }

    /// <summary>Phần cuối dài nhất của chuỗi trùng với phần đầu (chưa trọn) của một trong các thẻ.</summary>
    private static string PhanCuoiGiongDauThe(string chuoi, params string[] cacThe)
    {
        int dai = Math.Min(chuoi.Length, cacThe.Max(t => t.Length) - 1);
        for (; dai > 0; dai--)
        {
            string duoi = chuoi[^dai..];
            if (cacThe.Any(t => t.StartsWith(duoi, StringComparison.Ordinal)))
                return duoi;
        }
        return "";
    }
}

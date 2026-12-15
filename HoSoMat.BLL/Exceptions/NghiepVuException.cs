namespace HoSoMat.BLL.Exceptions;

/// <summary>Vi phạm quy tắc nghiệp vụ; thông điệp (tiếng Việt) được hiển thị trực tiếp cho người dùng.</summary>
public class NghiepVuException : Exception
{
    public NghiepVuException(string thongDiep) : base(thongDiep) { }
    public NghiepVuException(string thongDiep, Exception inner) : base(thongDiep, inner) { }
}

/// <summary>Người gọi không có quyền thực hiện thao tác (sai vai trò hoặc không sở hữu dữ liệu).</summary>
public class KhongDuQuyenException : NghiepVuException
{
    public KhongDuQuyenException(string thongDiep = "Bạn không có quyền thực hiện thao tác này.") : base(thongDiep) { }
}

/// <summary>Không tìm thấy dữ liệu được yêu cầu.</summary>
public class KhongTimThayException : NghiepVuException
{
    public KhongTimThayException(string thongDiep) : base(thongDiep) { }
}

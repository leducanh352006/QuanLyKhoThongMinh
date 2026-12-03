namespace QuanLyKho.Web.Infrastructure.Menu;

/// <summary>
/// Một mục menu trỏ tới một màn hình. <paramref name="VaiTro"/> là các vai trò được thấy mục này.
/// <paramref name="Phu"/> = true là màn hình danh mục, tra cứu hoặc cài đặt (ít dùng hằng ngày): menu bên trái gom các mục này vào
/// phần "Danh mục và tra cứu" thu gọn, để phần trên chỉ còn các việc làm hằng ngày.
/// </summary>
public sealed record MenuMuc(
    string Ten, string MoTa, string Area, string Controller, string Action, IReadOnlyList<string> VaiTro, bool Phu = false)
{
    /// <summary>Mục "Tổng quan" của một Area. Menu bên trái và trang chủ không hiện mục này nữa vì trang chủ đã liệt kê việc cần làm.</summary>
    public bool LaTongQuan => Controller == "TrangChu";
}

public sealed record MenuNhom(string Ten, IReadOnlyList<MenuMuc> Muc);

/// <summary>
/// Mỗi Area đóng góp menu của chính mình bằng một lớp implement interface này (đăng ký trong module của Area),
/// nên không ai phải sửa file menu chung và không xung đột khi gộp code.
/// </summary>
public interface IMenuNguon
{
    /// <summary>Thứ tự nhóm trong menu (nhỏ lên trước).</summary>
    int ThuTu { get; }

    MenuNhom LayNhom();
}

/// <summary>
/// Menu đã lọc theo vai trò, kèm Area đang mở để tô sáng. Mục đang chọn khớp cả Area lẫn Controller
/// (cùng Area có nhiều mục, chỉ tô đúng một).
/// </summary>
public sealed record MenuViewModel(IReadOnlyList<MenuNhom> Nhom, string? AreaHienTai, bool DangODauTrang, string? ControllerHienTai = null);

using QuanLyKho.Web.Contracts;
using QuanLyKho.Web.Infrastructure.Menu;

namespace QuanLyKho.Web.Infrastructure.QuyTrinh;

/// <summary>
/// Trả lời "người đang đăng nhập có làm được việc ở màn hình này không", dùng cho trang chủ (việc cần làm) và thanh bước của phiếu.
/// Làm được khi vai trò thấy màn hình đó trong menu VÀ có quyền thao tác trên chứng từ (bảng PhanQuyen). Hai điều kiện cùng lúc vì
/// quản trị viên có quyền trên phiếu nhập, xuất nhưng menu không có nhập kho, xuất kho: không đưa họ tới việc của thủ kho.
/// </summary>
public sealed class DuocLam(IMenuService menu, IPhanQuyenService phanQuyen, INguoiDungHienTai hienTai)
{
    public async Task<bool> Hoi(string area, string controller, LoaiChungTu? loai = null, QuyenThaoTac? quyen = null, CancellationToken ct = default)
    {
        var vaiTro = hienTai.Lay()?.TenVaiTro;
        if (vaiTro is null) return false;
        var thayManHinh = menu.LayMenu(vaiTro).SelectMany(n => n.Muc)
            .Any(m => m.Area == area && m.Controller == controller);
        if (!thayManHinh) return false;
        return loai is null || quyen is null || await phanQuyen.CoQuyenHienTai(loai.Value, quyen.Value, ct);
    }
}

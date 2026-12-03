using QuanLyKho.Web.Contracts;
using QuanLyKho.Web.Infrastructure.Menu;

namespace QuanLyKho.Web.Areas.HeThong.Services;

/// <summary>Menu của Area Hệ thống. Nhóm phụ trách thêm mục mới (mỗi màn hình một <see cref="MenuMuc"/>) vào đây.</summary>
public sealed class HeThongMenu : IMenuNguon
{
    public int ThuTu => 10;

    public MenuNhom LayNhom() => new("Hệ thống", new[]
    {
        new MenuMuc("Tổng quan", "Người dùng, phân quyền, kho, vị trí và tồn kho.", "HeThong", "TrangChu", "Index", new[] { VaiTroTen.QuanTriVien, VaiTroTen.QuanLyKho }),
        new MenuMuc("Người dùng", "Thêm, sửa, khóa tài khoản và đặt lại mật khẩu.", "HeThong", "NguoiDung", "Index", new[] { VaiTroTen.QuanTriVien }),
        new MenuMuc("Phân quyền", "Gán quyền Xem, Thêm, Sửa, Xóa, Duyệt cho từng vai trò theo loại chứng từ.", "HeThong", "PhanQuyen", "Index", new[] { VaiTroTen.QuanTriVien }),
        new MenuMuc("Kho", "Danh sách kho: thêm, sửa, ngừng hoạt động.", "HeThong", "Kho", "Index", new[] { VaiTroTen.QuanTriVien, VaiTroTen.QuanLyKho }, Phu: true),
        new MenuMuc("Vị trí", "Cây vị trí nhiều cấp tới từng ô, kích thước và sức chứa.", "HeThong", "ViTri", "Index", new[] { VaiTroTen.QuanTriVien, VaiTroTen.QuanLyKho, VaiTroTen.ThuKho }, Phu: true),
        new MenuMuc("Nhật ký", "Tra cứu ai làm gì, lúc nào; lọc theo người, thao tác, chứng từ và thời gian.", "HeThong", "NhatKy", "Index", new[] { VaiTroTen.QuanTriVien }),
        new MenuMuc("Lịch sử tồn", "Sổ cái biến động tồn theo lô và ô, lọc theo loại và thời gian; đối chiếu sổ cái với tồn kho.", "HeThong", "LichSuTon", "Index", new[] { VaiTroTen.QuanTriVien, VaiTroTen.QuanLyKho }, Phu: true),
        new MenuMuc("Gợi ý lấy hàng, xếp hàng", "Xem và duyệt gợi ý lấy hàng, gợi ý xếp hàng; duyệt xong hệ thống tự lập lệnh.", "HeThong", "GoiY", "Index", new[] { VaiTroTen.QuanTriVien, VaiTroTen.QuanLyKho, VaiTroTen.ThuKho }),
    });
}

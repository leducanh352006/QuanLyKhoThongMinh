using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuanLyKho.Tests.HeThong;
using QuanLyKho.Web.Areas.DieuChuyen;
using QuanLyKho.Web.Areas.DieuChuyen.Models;
using QuanLyKho.Web.Areas.HangHoa;
using QuanLyKho.Web.Areas.HeThong;
using QuanLyKho.Web.Areas.NhapKho;
using QuanLyKho.Web.Areas.NhapKho.Models;
using QuanLyKho.Web.Areas.XuatKho;
using QuanLyKho.Web.Areas.XuatKho.Models;
using QuanLyKho.Web.Contracts;
using QuanLyKho.Web.Data;
using QuanLyKho.Web.Infrastructure;
using QuanLyKho.Web.Infrastructure.Menu;
using QuanLyKho.Web.Infrastructure.QuyTrinh;

namespace QuanLyKho.Tests.QuyTrinh;

/// <summary>
/// Kiểm thử phần "dễ dùng": thanh bước của phiếu (bước đang làm, bước tiếp ở màn hình nào), menu gọn theo vai trò,
/// ai làm được bước nào, và trang chủ "Việc cần làm" của bốn vai trò.
/// </summary>
public class QuyTrinhTests
{
    private static IMenuService TaoMenu() =>
        new ServiceCollection().AddKhoInfrastructure().AddHeThong().AddNhapKho().AddXuatKho().AddHangHoa().AddDieuChuyen()
            .BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<IMenuService>();

    private static string? DangLam(QuyTrinhKetQua q) => q.Buoc.FirstOrDefault(b => b.TinhTrang == TinhTrangBuoc.DangLam)?.Ten;

    // ---- Thanh bước: trạng thái phiếu -> bước đang làm và màn hình bước tiếp ----

    [Theory]
    [InlineData(PhieuNhap.Nhap, "Xác nhận", "PhieuNhap", "Sua")]
    [InlineData(PhieuNhap.DaXacNhan, "Kiểm tra hàng", "PhieuNhap", "KiemTra")]
    [InlineData(PhieuNhap.DaKiemTra, "Xếp vào ô", "SapXep", "Xep")]
    public void PhieuNhap_TrangThaiRaBuocVaManHinhTiep(string trangThai, string buoc, string controller, string action)
    {
        var q = QuyTrinhPhieu.Nhap(trangThai);
        Assert.Equal(buoc, DangLam(q));
        Assert.Equal((controller, action), (q.Tiep!.Controller, q.Tiep.Action));
        Assert.Equal(TinhTrangBuoc.Xong, q.Buoc[0].TinhTrang);   // phiếu đã lưu thì bước lập phiếu đã xong
    }

    [Theory]
    [InlineData(PhieuXuat.Nhap, false, "Duyệt", "PhieuXuat", "Sua")]
    [InlineData(PhieuXuat.DaDuyet, false, "Lấy hàng", "LayHang", "Lay")]
    [InlineData(PhieuXuat.DangLayHang, true, "Lấy hàng", "LayHang", "Lay")]
    [InlineData(PhieuXuat.DangLayHang, false, "Đối chiếu", "DoiChieu", "Xem")]
    [InlineData(PhieuXuat.DaDoiChieu, false, "Xác nhận xuất", "XacNhanXuat", "Xem")]
    public void PhieuXuat_TrangThaiRaBuocVaManHinhTiep(string trangThai, bool conDong, string buoc, string controller, string action)
    {
        var q = QuyTrinhPhieu.Xuat(trangThai, conDong);
        Assert.Equal(buoc, DangLam(q));
        Assert.Equal((controller, action), (q.Tiep!.Controller, q.Tiep.Action));
    }

    [Fact]
    public void PhieuXuat_DuyetCanQuyenDuyet_CacBuocSauCanQuyenSua()
    {
        Assert.Equal(QuyenThaoTac.Duyet, QuyTrinhPhieu.Xuat(PhieuXuat.Nhap, false).Tiep!.Quyen);
        Assert.Equal(QuyenThaoTac.Sua, QuyTrinhPhieu.Xuat(PhieuXuat.DaDuyet, false).Tiep!.Quyen);
    }

    [Theory]
    [InlineData(PhieuChuyen.Nhap, "Duyệt", "Sua")]
    [InlineData(PhieuChuyen.DaDuyet, "Xuất ở kho đi", "Xuat")]
    [InlineData(PhieuChuyen.DangVanChuyen, "Nhận ở kho đến", "Nhan")]
    [InlineData(PhieuChuyen.NhanMotPhan, "Nhận ở kho đến", "Sua")]
    public void PhieuChuyen_TrangThaiRaBuocVaManHinhTiep(string trangThai, string buoc, string action)
    {
        var q = QuyTrinhPhieu.Chuyen(trangThai);
        Assert.Equal(buoc, DangLam(q));
        Assert.Equal(action, q.Tiep!.Action);
    }

    [Fact]
    public void PhieuXong_TatCaBuocDaXong_KhongCoBuocTiep()
    {
        foreach (var q in new[] { QuyTrinhPhieu.Nhap(PhieuNhap.HoanTat), QuyTrinhPhieu.Xuat(PhieuXuat.HoanTat, false), QuyTrinhPhieu.Chuyen(PhieuChuyen.DaNhan) })
        {
            Assert.All(q.Buoc, b => Assert.Equal(TinhTrangBuoc.Xong, b.TinhTrang));
            Assert.Null(q.Tiep);
            Assert.False(q.DaHuy);
        }
    }

    [Fact]
    public void PhieuHuy_KhongCoBuocDangLam_KhongCoBuocTiep()
    {
        foreach (var q in new[] { QuyTrinhPhieu.Nhap(PhieuNhap.DaHuy), QuyTrinhPhieu.Xuat(PhieuXuat.DaHuy, false), QuyTrinhPhieu.Chuyen(PhieuChuyen.DaHuy) })
        {
            Assert.True(q.DaHuy);
            Assert.Null(q.Tiep);
            Assert.Null(DangLam(q));
        }
    }

    // ---- Menu gọn: phần trên chỉ còn việc hằng ngày, danh mục và tra cứu gom xuống phần thu gọn, bỏ mục Tổng quan ----

    private static string[] MucChinh(string vaiTro) =>
        TaoMenu().LayMenu(vaiTro).SelectMany(n => n.Muc).Where(m => !m.Phu && !m.LaTongQuan).Select(m => m.Ten).ToArray();

    [Fact]
    public void ThuKho_MenuChinhConChinMuc()
    {
        Assert.Equal(new[]
        {
            "Gợi ý lấy hàng, xếp hàng", "Phiếu nhập", "Sắp xếp vào ô", "Phiếu xuất", "Lấy hàng", "Đối chiếu", "Xác nhận xuất",
            "Phiếu kiểm", "Phiếu chuyển kho",
        }, MucChinh(VaiTroTen.ThuKho));
        Assert.Equal(6, TaoMenu().LayMenu(VaiTroTen.ThuKho).SelectMany(n => n.Muc).Count(m => m.Phu));
    }

    [Fact]
    public void BonVaiTro_MenuChinhGonHonMenuCu()
    {
        Assert.Equal(new[] { "Phiếu xuất" }, MucChinh(VaiTroTen.NhanVienBanHang));
        Assert.Equal(9, MucChinh(VaiTroTen.QuanLyKho).Length);
        Assert.Equal(new[] { "Người dùng", "Phân quyền", "Nhật ký", "Gợi ý lấy hàng, xếp hàng", "Phiếu kiểm", "Phiếu chuyển kho" },
            MucChinh(VaiTroTen.QuanTriVien));
        foreach (var vt in new[] { VaiTroTen.QuanTriVien, VaiTroTen.QuanLyKho, VaiTroTen.ThuKho, VaiTroTen.NhanVienBanHang })
            Assert.True(MucChinh(vt).Length < TaoMenu().LayMenu(vt).Sum(n => n.Muc.Count), vt);
    }

    [Fact]
    public void MucPhu_VanThayDuoc_KhongMatQuyenVaoManHinh()
    {
        // Gom xuống phần thu gọn chỉ là cách hiển thị: vai trò vẫn thấy (và mở được) đúng các màn hình như trước.
        var ten = TaoMenu().LayMenu(VaiTroTen.ThuKho).SelectMany(n => n.Muc).Where(m => m.Phu).Select(m => m.Ten).ToHashSet();
        Assert.Superset(new HashSet<string> { "Vị trí", "Sản phẩm", "Lô hàng", "Tra cứu vị trí và tồn" }, ten);
    }

    // ---- Ai làm được bước nào: menu của vai trò + quyền trên chứng từ ----

    private static DuocLam TaoDuocLam(MoiTruongThu mt) => new(TaoMenu(), mt.PhanQuyen, mt.HienTai);

    [Theory]
    [InlineData(MoiTruongThu.ThuKho, true, false)]
    [InlineData(MoiTruongThu.QuanLyKho, true, true)]
    [InlineData(MoiTruongThu.NhanVienBanHang, false, false)]
    [InlineData(MoiTruongThu.QuanTriVien, false, false)]   // có quyền trên phiếu xuất nhưng menu không có xuất kho: không đưa tới việc của thủ kho
    public async Task DuocLam_LayHangVaDuyetPhieuXuat_TheoVaiTro(int maND, bool layHang, bool duyetXuat)
    {
        var mt = new MoiTruongThu();
        mt.DangNhapLa(maND);
        var dl = TaoDuocLam(mt);
        Assert.Equal(layHang, await dl.Hoi("XuatKho", "LayHang", LoaiChungTu.XK, QuyenThaoTac.Sua));
        Assert.Equal(duyetXuat, await dl.Hoi("XuatKho", "PhieuXuat", LoaiChungTu.XK, QuyenThaoTac.Duyet));
    }

    [Fact]
    public async Task DuocLam_ChuaDangNhap_KhongLamDuocGi()
    {
        var mt = new MoiTruongThu();
        Assert.False(await TaoDuocLam(mt).Hoi("HeThong", "GoiY"));
    }

    // ---- Trang chủ "Việc cần làm" trên CSDL thật: mỗi vai trò một danh sách việc khác nhau ----

    [CanSqlServerFact]
    public async Task ViecCanLam_BonVaiTro_ChiThayViecCuaMinh()
    {
        var tuyChon = new DbContextOptionsBuilder<KhoDbContext>().UseSqlServer(Environment.GetEnvironmentVariable(CanSqlServerFactAttribute.BienMoiTruong)).Options;
        await using var db = new KhoDbContext(tuyChon);

        async Task<string[]> TenViec(int maND)
        {
            var mt = new MoiTruongThu();
            mt.DangNhapLa(maND);
            var ds = await new ViecCanLamService(TaoDuocLam(mt), mt.HienTai, mt.NhatKy, db).LayAsync();
            Assert.NotNull(ds);
            Assert.All(ds!, v => Assert.True(v.SoLuong >= 0));
            return ds!.Select(v => v.Ten).ToArray();
        }

        var thuKho = await TenViec(MoiTruongThu.ThuKho);
        Assert.Contains("Phiếu chờ lấy hàng", thuKho);
        Assert.Contains("Hàng chờ xếp vào ô", thuKho);
        Assert.DoesNotContain("Phiếu xuất chờ duyệt", thuKho);          // thủ kho không có quyền duyệt phiếu xuất
        Assert.DoesNotContain("Phiếu chuyển chờ duyệt", thuKho);
        Assert.DoesNotContain(thuKho, t => t.StartsWith("Phiếu bạn lập"));   // việc theo dõi phiếu mình lập chỉ dành cho người bán hàng

        var quanLy = await TenViec(MoiTruongThu.QuanLyKho);
        Assert.Contains("Phiếu xuất chờ duyệt", quanLy);
        Assert.Contains("Mặt hàng dưới định mức", quanLy);

        var banHang = await TenViec(MoiTruongThu.NhanVienBanHang);
        Assert.Equal(new[] { "Phiếu bạn lập đang chờ duyệt", "Phiếu bạn lập kho đang xử lý" }, banHang);

        var quanTri = await TenViec(MoiTruongThu.QuanTriVien);
        Assert.DoesNotContain(quanTri, t => t.Contains("lấy hàng") || t.Contains("nhập"));   // menu quản trị không có nhập kho, xuất kho
        Assert.Contains("Phiếu chuyển chờ duyệt", quanTri);
    }

    [Fact]
    public async Task ViecCanLam_KhongCoCsdl_TraNull()
    {
        var mt = new MoiTruongThu();
        mt.DangNhapLa(MoiTruongThu.ThuKho);
        Assert.Null(await new ViecCanLamService(TaoDuocLam(mt), mt.HienTai, mt.NhatKy).LayAsync());
    }
}

using QuanLyKho.Web.Infrastructure;

namespace QuanLyKho.Tests.HeThong;

/// <summary>Giờ hiển thị và ngày lọc theo giờ Việt Nam (UTC+7) dù máy chạy test hay máy chủ đặt múi giờ nào.</summary>
public class GioVietNamTests
{
    [Fact]
    public void TuUtc_CongBayTieng()
    {
        var utc = new DateTime(2026, 12, 1, 2, 9, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 12, 1, 9, 9, 0), GioVietNam.TuUtc(utc));
    }

    [Fact]
    public void TuUtc_GiaTriDocTuCsdlKhongCoKind_VanHieuLaUtc()
    {
        var tuCsdl = new DateTime(2026, 11, 30, 20, 0, 0, DateTimeKind.Unspecified);
        Assert.Equal(new DateTime(2026, 12, 1, 3, 0, 0), GioVietNam.TuUtc(tuCsdl));
    }

    [Fact]
    public void DauNgayUtc_LaMuoiBayGioHomTruoc()
    {
        Assert.Equal(new DateTime(2026, 11, 30, 17, 0, 0), GioVietNam.DauNgayUtc(new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void HomNay_SauMuoiBayGioUtc_DaSangNgayMoi()
    {
        var gio = new GioCoDinh(new DateTimeOffset(2026, 11, 30, 18, 0, 0, TimeSpan.Zero));
        Assert.Equal(new DateOnly(2026, 12, 1), GioVietNam.HomNay(gio));
    }

    [Fact]
    public void TimeProviderVietNam_GioDiaPhuongLaGioVietNam()
    {
        Assert.Equal(TimeSpan.FromHours(7), new TimeProviderVietNam().LocalTimeZone.GetUtcOffset(DateTime.UtcNow));
    }

    private sealed class GioCoDinh(DateTimeOffset bayGio) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => bayGio;
    }
}

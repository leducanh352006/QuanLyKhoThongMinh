namespace QuanLyKho.Web.Infrastructure;

/// <summary>
/// Giờ hiển thị và ngày lọc của ứng dụng luôn theo giờ Việt Nam (UTC+7), không theo múi giờ của máy chủ.
/// Máy chủ thật (container Linux) chạy UTC nên dùng <c>ToLocalTime</c> hay <c>TimeZoneInfo.Local</c> sẽ hiện chậm 7 tiếng.
/// Dữ liệu vẫn lưu giờ UTC; chỉ đổi khi hiển thị hoặc khi đổi ngày người dùng chọn sang khoảng giờ UTC để lọc.
/// </summary>
public static class GioVietNam
{
    /// <summary>Múi giờ Việt Nam. Tên IANA dùng được trên Linux và Windows (.NET 6 trở lên); thiếu dữ liệu múi giờ thì dùng UTC+7 cố định (Việt Nam không đổi giờ theo mùa).</summary>
    public static readonly TimeZoneInfo MuiGio = TimMuiGio();

    /// <summary>Đổi một thời điểm lưu giờ UTC sang giờ Việt Nam để hiển thị.</summary>
    public static DateTime TuUtc(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), MuiGio);

    /// <summary>0 giờ của một ngày theo giờ Việt Nam, đổi sang UTC để so với cột thời gian lưu UTC.</summary>
    public static DateTime DauNgayUtc(DateOnly ngay) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(ngay.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified), MuiGio);

    /// <summary>Ngày hôm nay theo giờ Việt Nam.</summary>
    public static DateOnly HomNay(TimeProvider? gio = null) =>
        DateOnly.FromDateTime(TuUtc((gio ?? TimeProvider.System).GetUtcNow().UtcDateTime));

    private static TimeZoneInfo TimMuiGio()
    {
        foreach (var ten in new[] { "Asia/Ho_Chi_Minh", "SE Asia Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(ten); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.CreateCustomTimeZone("Asia/Ho_Chi_Minh", TimeSpan.FromHours(7), "Giờ Việt Nam", "Giờ Việt Nam");
    }
}

/// <summary>Đồng hồ hệ thống có múi giờ địa phương là giờ Việt Nam, để <see cref="TimeProvider.GetLocalNow"/> và <see cref="TimeProvider.LocalTimeZone"/> đúng trên máy chủ UTC.</summary>
public sealed class TimeProviderVietNam : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone => GioVietNam.MuiGio;
}

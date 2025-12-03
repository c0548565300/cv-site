namespace CvSite.API.Options
{
    public class CacheOptions
    {
        public int SlidingExpirationMinutes { get; set; } = 30;
        public int AbsoluteExpirationMinutes { get; set; } = 60;
    }
}

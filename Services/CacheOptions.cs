namespace AdoNetDataService.Services;

public sealed class CacheOptions
{
    public int ProductListSeconds { get; set; } = 60;
    public int ProductByIdSeconds { get; set; } = 30;
}

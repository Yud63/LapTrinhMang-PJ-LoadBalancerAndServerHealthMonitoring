using Shared.Config;

namespace Tests;

// Test cho Shared/Config (TV6). Mỗi test tạo file JSON tạm, gọi hàm, rồi xóa file.
public class ConfigLoaderTests
{
    // Lớp mẫu chỉ dùng trong test này
    public class SampleConfig
    {
        public string Name { get; set; } = "";
        public int Port { get; set; }
    }

    // Ghi một file JSON tạm, trả về đường dẫn
    private static string WriteTempFile(string json)
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString() + ".json");
        File.WriteAllText(path, json);
        return path;
    }

    [Fact]
    public void LoadFile_ValidJson_ReadsValues()
    {
        string path = WriteTempFile("{ \"name\": \"B1\", \"port\": 6001 }");
        try
        {
            SampleConfig config = ConfigLoader.LoadFile<SampleConfig>(path);

            Assert.Equal("B1", config.Name);
            Assert.Equal(6001, config.Port);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LoadFile_MissingFile_ThrowsConfigException()
    {
        string path = Path.Combine(Path.GetTempPath(), "khong-co-file-nay.json");

        Assert.Throws<ConfigException>(() => ConfigLoader.LoadFile<SampleConfig>(path));
    }

    [Fact]
    public void LoadFile_BadJson_ThrowsConfigException()
    {
        string path = WriteTempFile("{ day khong phai json");
        try
        {
            Assert.Throws<ConfigException>(() => ConfigLoader.LoadFile<SampleConfig>(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RequirePort_OutOfRange_ThrowsConfigException()
    {
        Assert.Throws<ConfigException>(() => ConfigCheck.RequirePort("lbPort", 70000));
        Assert.Throws<ConfigException>(() => ConfigCheck.RequirePort("lbPort", 0));
    }

    [Fact]
    public void RequirePort_ValidPort_DoesNotThrow()
    {
        ConfigCheck.RequirePort("lbPort", 5000);
    }

    [Fact]
    public void RequireNotEmpty_EmptyText_ThrowsConfigException()
    {
        Assert.Throws<ConfigException>(() => ConfigCheck.RequireNotEmpty("lbHost", ""));
    }
}

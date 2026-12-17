using System.Text.Json;

namespace Shared.Config;

// Đọc file cấu hình JSON thành một object C#.
//
// Quy ước của nhóm: trong Code/config có file mẫu "xxx.sample.json" (lb, backend, client).
// Mỗi người copy thành "xxx.local.json" rồi sửa IP/port. File .local.json không được commit.
// Vì vậy khi tìm file tên "xxx", ta ưu tiên xxx.local.json, không có thì dùng xxx.sample.json.
//
// Cách dùng:
//   StressConfig cfg = ConfigLoader.Load<StressConfig>("client");
//
// (Các lệnh using System, System.IO... đã được .NET tự thêm nhờ ImplicitUsings.)
public static class ConfigLoader
{
    // Tuỳ chọn khi đọc JSON:
    //  - không phân biệt hoa/thường tên trường (lbHost hay LbHost đều được)
    //  - cho phép ghi chú // và dấu phẩy thừa để người sửa file đỡ bị lỗi
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    // Tìm thư mục "config": đi từ thư mục chạy chương trình (bin/Debug/net10.0)
    // lên dần các thư mục cha cho tới khi thấy thư mục tên "config" có chứa file .json.
    public static string FindConfigFolder()
    {
        DirectoryInfo? current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current != null)
        {
            string candidate = Path.Combine(current.FullName, "config");

            if (Directory.Exists(candidate) && Directory.GetFiles(candidate, "*.json").Length > 0)
            {
                return candidate;
            }

            current = current.Parent; // lên thư mục cha; tới gốc ổ đĩa thì Parent = null
        }

        throw new ConfigException("Khong tim thay thu muc 'config' (Code/config) chua file .json");
    }

    // Tìm file cấu hình theo tên: ưu tiên .local.json, không có thì .sample.json.
    public static string FindConfigFile(string name)
    {
        string folder = FindConfigFolder();

        string localFile = Path.Combine(folder, name + ".local.json");
        if (File.Exists(localFile))
        {
            return localFile;
        }

        string sampleFile = Path.Combine(folder, name + ".sample.json");
        if (File.Exists(sampleFile))
        {
            return sampleFile;
        }

        throw new ConfigException("Khong tim thay " + name + ".local.json hoac "
                                  + name + ".sample.json trong " + folder);
    }

    // Đọc một file JSON cụ thể (đường dẫn đầy đủ) thành object kiểu T.
    public static T LoadFile<T>(string path) where T : class
    {
        if (!File.Exists(path))
        {
            throw new ConfigException("Khong tim thay file cau hinh: " + path);
        }

        // Bước 1: đọc toàn bộ chữ trong file
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex)
        {
            throw new ConfigException("Khong doc duoc file cau hinh: " + path, ex);
        }

        // Bước 2: chuyển chuỗi JSON thành object C# (gọi là "deserialize")
        T? result;
        try
        {
            result = JsonSerializer.Deserialize<T>(text, Options);
        }
        catch (JsonException ex)
        {
            throw new ConfigException("File cau hinh sai dinh dang JSON: " + path
                                      + " (" + ex.Message + ")", ex);
        }

        if (result == null)
        {
            throw new ConfigException("File cau hinh rong: " + path);
        }

        return result;
    }

    // Gộp 2 bước: tìm file theo tên rồi đọc.
    public static T Load<T>(string name) where T : class
    {
        string path = FindConfigFile(name);
        return LoadFile<T>(path);
    }
}

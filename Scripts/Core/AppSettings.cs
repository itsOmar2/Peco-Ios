using Godot;
using System;
using System.Text.Json;

public class SettingsData
{
    public string AccountName { get; set; } = "";     // username (unique, used to log in / add friends)
    public string DisplayName { get; set; } = "";     // name other players see
    public string SessionToken { get; set; } = "";    // "remember me" token (never the password)
    public string ServerUrl { get; set; } = ServerConfig.Default;
    public bool AutoConnect { get; set; } = true;
    public bool TouchControls { get; set; } = false;
    public string LogoPath { get; set; } = "";
    public string BackgroundPath { get; set; } = "";
    public string BackgroundColor { get; set; } = "#E9ECF1";
    public AvatarData Avatar { get; set; } = new AvatarData();
}

/// <summary>Persistent user settings (user://settings.json) + logo/background branding.</summary>
public static class AppSettings
{
    private const string FilePath = "user://settings.json";
    public static SettingsData Data = new SettingsData();
    public static event Action BrandingChanged;
    public static event Action AvatarChanged;

    /// <summary>Call after changing Data.Avatar: saves, refreshes UI and tells the server.</summary>
    public static void CommitAvatar()
    {
        Save();
        AvatarChanged?.Invoke();
        NetManager.I?.UpdateAvatar();
    }

    public static void Load()
    {
        try
        {
            if (FileAccess.FileExists(FilePath))
                Data = JsonSerializer.Deserialize<SettingsData>(FileAccess.GetFileAsString(FilePath)) ?? new SettingsData();
        }
        catch (Exception e) { GD.PrintErr("Settings load failed: " + e.Message); Data = new SettingsData(); }

        if (string.IsNullOrWhiteSpace(Data.ServerUrl)) Data.ServerUrl = ServerConfig.Default;
        if (Data.Avatar == null) Data.Avatar = new AvatarData();
        Save();
    }

    public static void Save()
    {
        try
        {
            using var f = FileAccess.Open(FilePath, FileAccess.ModeFlags.Write);
            f?.StoreString(JsonSerializer.Serialize(Data, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e) { GD.PrintErr("Settings save failed: " + e.Message); }
    }

    /// <summary>kind = "logo" or "background". Copies the picked image into user://branding.</summary>
    public static bool SetImage(string kind, string sourcePath)
    {
        var img = Image.LoadFromFile(sourcePath);
        if (img == null || img.IsEmpty()) return false;
        int maxW = kind == "logo" ? 512 : 1920;
        if (img.GetWidth() > maxW) img.Resize(maxW, Math.Max(1, img.GetHeight() * maxW / img.GetWidth()));
        DirAccess.MakeDirRecursiveAbsolute("user://branding");
        string dst = $"user://branding/{kind}.png";
        img.SavePng(dst);
        if (kind == "logo") Data.LogoPath = dst; else Data.BackgroundPath = dst;
        Save();
        BrandingChanged?.Invoke();
        return true;
    }

    public static void ClearImage(string kind)
    {
        if (kind == "logo") Data.LogoPath = ""; else Data.BackgroundPath = "";
        Save();
        BrandingChanged?.Invoke();
    }

    public static void SetBackgroundColor(Color c)
    {
        Data.BackgroundColor = "#" + c.ToHtml(false);
        Save();
        BrandingChanged?.Invoke();
    }

    public static Texture2D LoadTexture(string path)
    {
        if (string.IsNullOrEmpty(path) || !FileAccess.FileExists(path)) return null;
        var img = Image.LoadFromFile(path);
        return img == null || img.IsEmpty() ? null : ImageTexture.CreateFromImage(img);
    }
}

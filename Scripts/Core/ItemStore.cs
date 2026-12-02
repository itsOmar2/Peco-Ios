using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

public class ItemDef
{
    public string Id { get; set; }
    public string Kind { get; set; }      // Shirt / Pants / Hat
    public string Name { get; set; }
    public string Image { get; set; } = "";   // user://items/<id>.png (Shirt, Pants)
    public HatDef Hat { get; set; }           // (Hat)
}

/// <summary>User-made clothing and hats (user://items.json + PNGs in user://items/).</summary>
public static class ItemStore
{
    private const string FilePath = "user://items.json";
    public static List<ItemDef> Items = new List<ItemDef>();
    public static event Action Changed;

    public static void Load()
    {
        try
        {
            if (FileAccess.FileExists(FilePath))
                Items = JsonSerializer.Deserialize<List<ItemDef>>(FileAccess.GetFileAsString(FilePath)) ?? new List<ItemDef>();
        }
        catch (Exception e) { GD.PrintErr("Items load failed: " + e.Message); Items = new List<ItemDef>(); }
    }

    private static void Save()
    {
        using var f = FileAccess.Open(FilePath, FileAccess.ModeFlags.Write);
        f?.StoreString(JsonSerializer.Serialize(Items));
        Changed?.Invoke();
    }

    public static (int w, int h) TemplateSize(string kind) =>
        kind == "Shirt" ? (AvatarTextures.ShirtW, AvatarTextures.ShirtH) : (AvatarTextures.PantsW, AvatarTextures.PantsH);

    /// <summary>Loads any image and normalises it to the template size (RGBA).</summary>
    public static Image LoadNormalized(string kind, string path)
    {
        var img = Image.LoadFromFile(path);
        if (img == null || img.IsEmpty()) return null;
        img.Convert(Image.Format.Rgba8);
        var (w, h) = TemplateSize(kind);
        if (img.GetWidth() != w || img.GetHeight() != h) img.Resize(w, h, Image.Interpolation.Bilinear);
        return img;
    }

    /// <summary>Base64 PNG small enough to send over the network (tries smaller sizes if needed).</summary>
    public static string EncodeForNet(Image normalized, string kind)
    {
        (int w, int h)[] sizes = kind == "Shirt"
            ? new[] { (768, 288), (512, 192), (384, 144) }
            : new[] { (384, 288), (256, 192), (192, 144) };
        string last = "";
        foreach (var (w, h) in sizes)
        {
            var copy = (Image)normalized.Duplicate();
            copy.Resize(w, h, Image.Interpolation.Bilinear);
            last = Convert.ToBase64String(copy.SavePngToBuffer());
            if (last.Length <= 350_000) return last;
        }
        return last;
    }

    public static ItemDef CreateTexture(string kind, string name, string srcPath)
    {
        var img = LoadNormalized(kind, srcPath);
        if (img == null) return null;
        DirAccess.MakeDirRecursiveAbsolute("user://items");
        string id = Guid.NewGuid().ToString("N").Substring(0, 12);
        string dst = $"user://items/{id}.png";
        img.SavePng(dst);
        var it = new ItemDef { Id = id, Kind = kind, Name = string.IsNullOrWhiteSpace(name) ? kind : name.Trim(), Image = dst };
        Items.Add(it);
        Save();
        return it;
    }

    public static ItemDef CreateHat(string name, HatDef def)
    {
        string id = Guid.NewGuid().ToString("N").Substring(0, 12);
        var it = new ItemDef { Id = id, Kind = "Hat", Name = string.IsNullOrWhiteSpace(name) ? "Hat" : name.Trim(), Hat = def };
        Items.Add(it);
        Save();
        return it;
    }

    public static void Equip(ItemDef it)
    {
        var a = AppSettings.Data.Avatar;
        if (it.Kind == "Shirt" || it.Kind == "Pants")
        {
            var img = Image.LoadFromFile(it.Image);
            if (img == null) return;
            img.Convert(Image.Format.Rgba8);
            string b64 = EncodeForNet(img, it.Kind);
            if (it.Kind == "Shirt") { a.ShirtTex = b64; a.ShirtItem = it.Id; }
            else { a.PantsTex = b64; a.PantsItem = it.Id; }
        }
        else if (it.Kind == "Hat")
        {
            a.CustomHat = it.Hat;
            a.HatItem = it.Id;
            a.Hat = "None";
        }
        AppSettings.CommitAvatar();
    }

    public static void Unequip(string kind)
    {
        var a = AppSettings.Data.Avatar;
        if (kind == "Shirt") { a.ShirtTex = ""; a.ShirtItem = ""; }
        else if (kind == "Pants") { a.PantsTex = ""; a.PantsItem = ""; }
        else if (kind == "Hat") { a.CustomHat = null; a.HatItem = ""; }
        AppSettings.CommitAvatar();
    }

    public static void Delete(ItemDef it)
    {
        var a = AppSettings.Data.Avatar;
        bool wasWorn = a.ShirtItem == it.Id || a.PantsItem == it.Id || a.HatItem == it.Id;
        if (!string.IsNullOrEmpty(it.Image) && FileAccess.FileExists(it.Image))
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(it.Image));
        Items.Remove(it);
        Save();
        if (wasWorn) Unequip(it.Kind);
    }

    public static bool IsEquipped(ItemDef it)
    {
        var a = AppSettings.Data.Avatar;
        return a.ShirtItem == it.Id || a.PantsItem == it.Id || a.HatItem == it.Id;
    }
}

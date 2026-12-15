using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using JobExperienceWorld.UI;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 지시서 051: Theme/Tokens.uss의 `--color-*`와 UiPalette(C#)가 같은 이름·같은 값인지 확인한다.
/// 한쪽만 고치면 실패한다. Test Runner → EditMode.
/// </summary>
public class UiPaletteTests
{
    private const string TokensPath = "Assets/_Project/UI/Theme/Tokens.uss";

    private static Dictionary<string, Color32> ReadUssColors()
    {
        var text = File.ReadAllText(TokensPath);
        var colors = new Dictionary<string, Color32>();
        foreach (Match m in Regex.Matches(text, @"--color-([a-z0-9-]+)\s*:\s*([^;]+);"))
        {
            colors[ToPascal(m.Groups[1].Value)] = ParseColor(m.Groups[2].Value.Trim(), m.Groups[1].Value);
        }
        return colors;
    }

    private static Dictionary<string, Color32> ReadPaletteColors()
    {
        var colors = new Dictionary<string, Color32>();
        foreach (var field in typeof(UiPalette).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.FieldType == typeof(Color32)) colors[field.Name] = (Color32)field.GetValue(null);
        }
        return colors;
    }

    private static string ToPascal(string kebab)
    {
        var parts = kebab.Split('-');
        for (var i = 0; i < parts.Length; i++) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
        return string.Join("", parts);
    }

    private static Color32 ParseColor(string value, string name)
    {
        var hex = Regex.Match(value, @"^#([0-9a-fA-F]{6})$");
        if (hex.Success)
        {
            var rgb = Convert.ToInt32(hex.Groups[1].Value, 16);
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        var rgba = Regex.Match(value, @"^rgba\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*([0-9.]+)\s*\)$");
        if (rgba.Success)
        {
            var alpha = float.Parse(rgba.Groups[4].Value, CultureInfo.InvariantCulture);
            return new Color32(byte.Parse(rgba.Groups[1].Value), byte.Parse(rgba.Groups[2].Value), byte.Parse(rgba.Groups[3].Value),
                (byte)Mathf.RoundToInt(alpha * 255f));
        }

        Assert.Fail($"--color-{name}: 읽을 수 없는 값 '{value}' (#rrggbb 또는 rgba(r, g, b, a)만 쓴다)");
        return default;
    }

    [Test]
    public void TokensUss_HasColors()
    {
        Assert.That(ReadUssColors().Count, Is.GreaterThanOrEqualTo(10), $"{TokensPath}에서 --color-* 토큰을 거의 못 찾았다");
    }

    [Test]
    public void UiPalette_MatchesTokensUss()
    {
        var uss = ReadUssColors();
        var palette = ReadPaletteColors();
        var problems = new List<string>();

        foreach (var pair in uss)
        {
            if (!palette.TryGetValue(pair.Key, out var c)) problems.Add($"UiPalette.{pair.Key} 없음 (Tokens.uss에는 있음)");
            else if (!c.Equals(pair.Value)) problems.Add($"{pair.Key}: Tokens.uss {pair.Value} ≠ UiPalette {c}");
        }
        foreach (var name in palette.Keys)
        {
            if (!uss.ContainsKey(name)) problems.Add($"Tokens.uss에 --color-{name} 없음 (UiPalette에는 있음)");
        }

        Assert.That(problems, Is.Empty, string.Join("\n", problems));
    }
}

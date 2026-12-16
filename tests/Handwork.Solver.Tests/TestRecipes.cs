using Newtonsoft.Json.Linq;

namespace Handwork.Solver.Tests;

public static class TestRecipes
{
    public static string GamePath =>
        Environment.GetEnvironmentVariable("VINTAGE_STORY")
        ?? @"C:\Users\kelaia\AppData\Roaming\VS";

    public static string RecipeDir(string kind) =>
        Path.Combine(GamePath, "assets", "survival", "recipes", kind);

    public static List<(string Name, string File)> Files(string kind)
    {
        var dir = RecipeDir(kind);
        if (!Directory.Exists(dir)) throw new DirectoryNotFoundException(dir);
        return Directory.GetFiles(dir, "*.json")
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(f => (Path.GetFileNameWithoutExtension(f), f))
            .ToList();
    }

    public static List<(string Name, bool[,,] Target)> LoadTargets(string file, int quantityLayers, bool rotateRecipe)
    {
        string text = File.ReadAllText(file);
        JToken token = JToken.Parse(text);
        var result = new List<(string, bool[,,])>();

        if (token is JArray arr)
        {
            int idx = 0;
            foreach (var item in arr)
            {
                var obj = (JObject)item;
                string name = obj["name"]?.ToString() ?? $"{Path.GetFileNameWithoutExtension(file)}[{idx}]";
                JArray pattern = (JArray)obj["pattern"]!;
                result.Add((name, PatternToVoxels(pattern, quantityLayers, rotateRecipe)));
                idx++;
            }
        }
        else
        {
            var obj = (JObject)token;
            string name = obj["name"]?.ToString() ?? Path.GetFileNameWithoutExtension(file);
            JArray pattern = (JArray)obj["pattern"]!;
            result.Add((name, PatternToVoxels(pattern, quantityLayers, rotateRecipe)));
        }

        return result;
    }

    public static bool[,,] PatternToVoxels(JArray pattern, int quantityLayers, bool rotateRecipe)
    {
        // Pattern JSON shape: [ layer ][ row ][ char ]
        int height = pattern.Count;
        int width = ((JArray)pattern[0]!).Count;
        int length = ((string)((JArray)pattern[0]!)[0]!).Length;

        var voxels = new bool[16, quantityLayers, 16];

        if (height > quantityLayers || width > 16 || length > 16)
            throw new InvalidOperationException("Recipe out of bounds");

        int startX = (16 - width) / 2;
        int startZ = (16 - length) / 2;

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                string row = (string)(((JArray)pattern[y]!)[x])!;
                if (row.Length != length)
                    throw new InvalidOperationException("Inconsistent row length");
                for (int z = 0; z < length; z++)
                {
                    bool solid = row[z] != '_' && row[z] != ' ';
                    if (rotateRecipe)
                        voxels[z + startZ, y, x + startX] = solid;
                    else
                        voxels[x + startX, y, z + startZ] = solid;
                }
            }
        }

        return voxels;
    }

    public static bool[,] To2D(bool[,,] v)
    {
        var r = new bool[16, 16];
        for (int x = 0; x < 16; x++)
        for (int z = 0; z < 16; z++)
            r[x, z] = v[x, 0, z];
        return r;
    }
}

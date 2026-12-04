using ForeverSky.Api;

namespace ForeverSky.Tests.Api;

public class DotEnvTests
{
    [Fact]
    public void Loads_values_from_a_parent_folder_skipping_comments_and_blanks()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        var child = Directory.CreateDirectory(Path.Combine(root, "a", "b")).FullName;
        var key = $"JCI_TEST_{Guid.NewGuid():N}";
        File.WriteAllText(Path.Combine(root, ".env"), $"# comment\n\n{key}=\"hello\"\n{key}_EMPTY=\nnot a setting\n");

        Assert.Equal(Path.Combine(root, ".env"), DotEnv.Load(child));
        Assert.Equal("hello", Environment.GetEnvironmentVariable(key));
        Assert.Null(Environment.GetEnvironmentVariable($"{key}_EMPTY"));
    }

    [Fact]
    public void Real_environment_variables_win_over_the_file()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        var key = $"JCI_TEST_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(key, "from-environment");
        File.WriteAllText(Path.Combine(root, ".env"), $"{key}=from-file\n");

        DotEnv.Load(root);

        Assert.Equal("from-environment", Environment.GetEnvironmentVariable(key));
    }
}

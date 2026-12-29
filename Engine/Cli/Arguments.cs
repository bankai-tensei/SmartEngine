namespace SmartEngine.Cli;

/// <summary>Command-line arguments, consumed one by one; <see cref="End"/> rejects whatever is left.</summary>
internal sealed class Arguments(IEnumerable<string> args)
{
    private readonly List<string> _args = [.. args];

    public bool Flag(string name) => _args.Remove(name);

    public string? Value(string name)
    {
        int i = _args.IndexOf(name);
        if (i < 0) return null;
        if (i + 1 >= _args.Count) throw new SmartException($"{name} needs a value.");
        var value = _args[i + 1];
        _args.RemoveRange(i, 2);
        return value;
    }

    /// <summary>The next argument that is not an option, or null. (help and version may be spelled as options.)</summary>
    public string? Next()
    {
        int i = _args.FindIndex(x => !x.StartsWith("--", StringComparison.Ordinal) || x is "--help" or "--version");
        if (i < 0) return null;
        var value = _args[i];
        _args.RemoveAt(i);
        return value;
    }

    /// <summary>All further arguments that are not options.</summary>
    public List<string> Rest()
    {
        List<string> rest = [];
        while (Next() is { } value) rest.Add(value);
        return rest;
    }

    public void End()
    {
        if (_args.Count > 0) throw new SmartException($"unexpected argument: {string.Join(' ', _args)}. See: smart help");
    }

    public static IEnumerable<string> Without(string[] args, string valueOption)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == valueOption) i++;
            else yield return args[i];
        }
    }
}

namespace Xmip.Surface.Test;

/// <summary>
/// The one wildcard every surface matches with (ADR-0059 clauses 7 and 8, read
/// for the surfaces that are not PowerShell). What is asserted here is what
/// <c>-like</c> does, because an operator who learns the pattern at the prompt
/// must be right at the command line and on the page — and, where this cannot
/// be <c>-like</c>, what it does instead.
/// </summary>
public sealed class ScopePatternTest
{
    private static readonly TestCluster s_cluster = TestCluster.Read();

    // The cluster, two of its nodes by what each declares, and the receiving
    // one's scope: the patterns below are built from these names.
    private static readonly string s_name = s_cluster.Name;
    private static readonly string s_receiver = s_cluster.WithRole("receiving");
    private static readonly string s_nodes = $"{s_cluster.Scope}/node";
    private static readonly string s_node = $"{s_nodes}/{s_receiver}";

    [Fact]
    public void APatternWithNoWildcardIsTheScopeItself()
    {
        Assert.True(ScopePattern.Matches(s_node, s_node));

        // Not a substring, either way about: exactness is the whole point of a
        // parameter that takes no wildcard.
        Assert.False(ScopePattern.Matches(s_node, "node"));
        Assert.False(ScopePattern.Matches(s_node, s_nodes));
        Assert.False(ScopePattern.Matches(s_node, $"{s_nodes}/{s_receiver[..^1]}"));
        Assert.False(ScopePattern.Matches($"{s_node}bet", s_node));
    }

    /// <summary>
    /// ADR-0059 clause 8: <c>Rust.Style</c> is a real test name, and as a
    /// regular expression it would also catch <c>RustXStyle</c>. A wildcard
    /// reads the dot as the operator typed it.
    /// </summary>
    [Fact]
    public void ADotIsADotAndNotAnyCharacter()
    {
        string scope = $"{s_node}/test/Rust.Style";
        string other = $"{s_node}/test/RustXStyle";

        Assert.True(ScopePattern.Matches(scope, scope));
        Assert.False(ScopePattern.Matches(other, scope));
        Assert.True(ScopePattern.Matches(scope, "*/Rust.*"));
        Assert.False(ScopePattern.Matches(other, "*/Rust.*"));
    }

    [Fact]
    public void AStarIsAnyRunAndAQuestionMarkIsExactlyOne()
    {
        string start = $"{s_nodes}/{s_receiver[..1]}*";
        string oneMore = $"{s_nodes}/{s_receiver[..^1]}?";

        Assert.True(ScopePattern.Matches(s_node, start));
        Assert.True(ScopePattern.Matches(s_node, oneMore));
        Assert.False(ScopePattern.Matches($"{s_node}s", oneMore));
        Assert.True(ScopePattern.Matches(s_node, "*"));
        Assert.True(ScopePattern.Matches(ScopeTree.Root, "*"));

        // A star matches nothing at all, as it does in -like.
        Assert.True(ScopePattern.Matches(s_cluster.Scope, $"{s_cluster.Scope}*"));
    }

    [Fact]
    public void AStarCrossesASlashAsItDoesInLike()
    {
        string stage = $"{s_cluster.Scope}/*/ReceiveLocation";

        Assert.True(ScopePattern.Matches($"{s_node}/ReceiveLocation", stage));
        Assert.True(ScopePattern.Matches($"{s_node}/ReceiveLocation/tcp", $"{s_cluster.Scope}/*"));
        Assert.False(ScopePattern.Matches($"{s_node}/ReceiveLocation/tcp", stage));
    }

    [Fact]
    public void MatchingIsCaseInsensitiveAndInvariant()
    {
        string lower = s_name.ToLowerInvariant();
        string upper = s_receiver.ToUpperInvariant();

        Assert.True(ScopePattern.Matches(s_node, $"xmip:///{lower}/NODE/{upper[..1]}*"));
        Assert.True(ScopePattern.Matches(s_node, $"{s_name}/NODE/{s_receiver}"));

        // The segments are case-insensitive; the scheme is read the one way
        // ScopeTree reads it, lower case, as every publisher writes it.
        Assert.False(ScopePattern.Matches(s_node, $"XMIP:///{s_name}/node/{s_receiver}"));
    }

    /// <summary>
    /// A scope is read as a scope on both sides before the comparison, so the
    /// scheme, the authority and a trailing slash cannot make two spellings of
    /// one pattern. That is where this departs from <c>-like</c> over raw text,
    /// and it departs on purpose.
    /// </summary>
    [Fact]
    public void BothSidesAreReadAsScopesFirst()
    {
        Assert.True(ScopePattern.Matches(s_node, $"{s_name}/node/{s_receiver[..1]}*"));
        Assert.True(
            ScopePattern.Matches($"xmip://host:9000/{s_name}/node/{s_receiver}", s_node));
        Assert.True(ScopePattern.Matches($"{s_node}/", s_node));
        Assert.Equal(s_node, ScopePattern.Normal($"{s_node}/"));
    }

    /// <summary>
    /// The documented departure: <c>-like</c> reads <c>[a-c]</c> as a set and a
    /// backtick as an escape, and this does not. Both are literal here, and no
    /// scope the estate publishes carries either.
    /// </summary>
    [Fact]
    public void ACharacterSetIsLiteralAndIsNotASet()
    {
        string set = $"{s_nodes}/[{s_receiver[..1]}x]{s_receiver[1..]}";

        Assert.False(ScopePattern.Matches(s_node, set));
        Assert.True(ScopePattern.Matches(set, set));
    }

    [Fact]
    public void APatternThatMatchesNothingMatchesNothing()
    {
        string[] scopes =
        [
            s_cluster.Scope, .. s_cluster.Nodes.Select(node => $"{s_nodes}/{node}"),
        ];

        Assert.DoesNotContain(
            scopes, scope => ScopePattern.Matches(scope, $"{s_node}-absent*"));
        Assert.DoesNotContain(
            scopes, scope => ScopePattern.Matches(scope, $"{s_cluster.Scope}-absent*"));
    }
}

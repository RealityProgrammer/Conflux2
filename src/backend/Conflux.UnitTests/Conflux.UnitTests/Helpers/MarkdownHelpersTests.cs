using Conflux.Application.Helpers;
using Markdig;

namespace Conflux.UnitTests.Helpers;

[Category(nameof(MarkdownHelpers)), CategoryPrefixDisplayName]
public sealed class MarkdownHelpersTests {
    [Test]
    public async Task ExtractEmojiIds_InsideText_ShouldBeIncluded() {
        Guid value = Guid.Parse("b9940414-5385-4966-8279-01857d1b63e1");
        
        var document = Markdown.Parse($"hello :e{value}:");
        
        var emojiIds = MarkdownHelpers.ExtractEmojiIds(document);
        emojiIds.Should().ContainSingle().Which.Should().Be(value);
    }
    
    [Test]
    public async Task ExtractEmojiIds_InsideQuoteblock_ShouldBeIncluded() {
        Guid value = Guid.Parse("b9940414-5385-4966-8279-01857d1b63e1");
        
        var document = Markdown.Parse($"> hello :e{value}:");
        
        var emojiIds = MarkdownHelpers.ExtractEmojiIds(document);
        emojiIds.Should().ContainSingle().Which.Should().Be(value);
    }
    
    [Test]
    public async Task ExtractEmojiIds_InsideCodeInline_ShouldNotBeIncluded() {
        var document = Markdown.Parse("hello `:eb9940414-5385-4966-8279-01857d1b63e1:`");

        var emojiIds = MarkdownHelpers.ExtractEmojiIds(document);

        emojiIds.Should().BeEmpty();
    }
    
    [Test]
    public async Task ExtractEmojiIds_InsideFencedCodeBlock_ShouldNotBeIncluded() {
        var document = Markdown.Parse(
            """
            test
            ```cs
            :eb9940414-5385-4966-8279-01857d1b63e1:
            ```
            """
        );
        
        var emojiIds = MarkdownHelpers.ExtractEmojiIds(document);

        emojiIds.Should().BeEmpty();
    }
    
    [Test]
    public async Task ExtractMentionUserIds_InsideText_ShouldBeIncluded() {
        Guid value = Guid.Parse("b9940414-5385-4966-8279-01857d1b63e1");
        
        var document = Markdown.Parse($"hello :m{value}:");
        
        var userIds = MarkdownHelpers.ExtractMentionUserIds(document);
        userIds.Should().ContainSingle().Which.Should().Be(value);
    }
    
    [Test]
    public async Task ExtractMentionUserIds_InsideQuoteblock_ShouldNotBeIncluded() {
        Guid value = Guid.Parse("b9940414-5385-4966-8279-01857d1b63e1");
        
        var document = Markdown.Parse($"> hello :m{value}:");
        
        var userIds = MarkdownHelpers.ExtractMentionUserIds(document);
        userIds.Should().BeEmpty();
    }
    
    [Test]
    public async Task ExtractMentionUserIds_InsideCodeInline_ShouldNotBeIncluded() {
        var document = Markdown.Parse("hello `:mb9940414-5385-4966-8279-01857d1b63e1:`");

        var userIds = MarkdownHelpers.ExtractMentionUserIds(document);
        userIds.Should().BeEmpty();
    }
    
    [Test]
    public async Task ExtractMentionUserIds_InsideFencedCodeBlock_ShouldNotBeIncluded() {
        var document = Markdown.Parse(
            """
            test
            ```cs
            :mb9940414-5385-4966-8279-01857d1b63e1:
            ```
            """
        );
        
        var userIds = MarkdownHelpers.ExtractMentionUserIds(document);
        userIds.Should().BeEmpty();
    }
}
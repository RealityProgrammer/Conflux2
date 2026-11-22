using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using System.Text.RegularExpressions;

namespace Conflux.Application.Helpers;

public static partial class MarkdownHelpers {
    public static HashSet<Guid> ExtractEmojiIds(MarkdownDocument document) {
        var emojiIds = new HashSet<Guid>();
        
        foreach (Block block in document) {
            TraverseObject(block, emojiIds);
        }

        return emojiIds;
        
        static void TraverseObject(MarkdownObject markdownObject, HashSet<Guid> emojiIds) {
            while (true) {
                // skip these blocks
                if (markdownObject is CodeBlock or FencedCodeBlock or CodeInline) {
                    return;
                }

                switch (markdownObject) {
                    case ContainerBlock containerBlock:
                        foreach (var children in containerBlock) {
                            TraverseObject(children, emojiIds);
                        }
                        break;

                    case LeafBlock leafBlock:
                        if (leafBlock.Inline is { } inline) {
                            markdownObject = inline;
                            continue;
                        }
                        break;

                    case ContainerInline containerInline:
                        foreach (var children in containerInline) {
                            TraverseObject(children, emojiIds);
                        }
                        break;

                    case LiteralInline literalInline:
                        var text = literalInline.Content.AsSpan();

                        foreach (var match in EmojiRegex.EnumerateMatches(text)) {
                            ReadOnlySpan<char> slice = text.Slice(match.Index + 2, match.Length - 3);

                            if (Guid.TryParse(slice, out Guid emojiId)) {
                                emojiIds.Add(emojiId);
                            }
                        }
                        break;
                }
                break;
            }
        }
    }

    public static HashSet<Guid> ExtractMentionUserIds(MarkdownDocument document) {
        var emojiIds = new HashSet<Guid>();

        foreach (Block block in document) {
            TraverseObject(block, emojiIds);
        }

        return emojiIds;
        
        static void TraverseObject(MarkdownObject markdownObject, HashSet<Guid> userIds) {
            while (true) {
                // skip these blocks
                if (markdownObject is CodeBlock or FencedCodeBlock or CodeInline or QuoteBlock) {
                    return;
                }

                switch (markdownObject) {
                    case ContainerBlock containerBlock:
                        foreach (var children in containerBlock) {
                            TraverseObject(children, userIds);
                        }
                        break;

                    case LeafBlock leafBlock:
                        if (leafBlock.Inline is { } inline) {
                            markdownObject = inline;
                            continue;
                        }
                        break;

                    case ContainerInline containerInline:
                        foreach (var children in containerInline) {
                            TraverseObject(children, userIds);
                        }
                        break;

                    case LiteralInline literalInline:
                        var text = literalInline.Content.AsSpan();

                        foreach (var match in MentionUserRegex.EnumerateMatches(text)) {
                            ReadOnlySpan<char> userIdSlice = text.Slice(match.Index + 2, match.Length - 3);

                            if (Guid.TryParse(userIdSlice, out Guid userId)) {
                                userIds.Add(userId);
                            }
                        }
                        break;
                }
                break;
            }
        }
    }

    [GeneratedRegex(@":e([\da-f\-]+):", RegexOptions.Compiled)]
    public static partial Regex EmojiRegex { get; }
    
    [GeneratedRegex(@":m([\da-f\-]+):", RegexOptions.Compiled)]
    public static partial Regex MentionUserRegex { get; }
}
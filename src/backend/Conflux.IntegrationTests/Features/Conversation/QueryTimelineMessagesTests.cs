using Conflux.Domain;
using Conflux.Domain.Dto;
using Conflux.Domain.Enums;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi;
using Microsoft.AspNetCore.WebUtilities;

namespace Conflux.IntegrationTests.Features.Conversation;

public sealed class QueryTimelineMessagesTests : IntegrationTestsBase {
    [Test]
    public async Task QueryTimelineMessages_NoConversation_Returns404() {
        var client = Factory.CreateClient();
        await QuickSetupUser(client, 1);
        
        await SetAntiforgeryToken(client);

        using var response = await client.GetAsync($"api/conversations/{Guid.Empty}/messages");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessageDto>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();

        apiResponse.Error.Code.Should().Be(nameof(Errors.ResourceNotFound));
        apiResponse.Error.Message.Should().Contain("Conversation");
    }
    
    [Test]
    public async Task QueryTimelineMessages_DirectConversationDisallowOutsider_Returns400Or403() {
        // setup 2 users, and friendship between them
        (_, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        var client3 = Factory.CreateClient();
        await QuickSetupUser(client3, 3);
        
        // clients should already have antiforgery tokens at this point
        using var response = await client3.GetAsync($"api/conversations/{conversationId}/messages");
        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.Forbidden);
    }

    [Test]
    [Arguments(20, MessageLoadDirection.Latest, null, true, null, 10, 10, 10)]      // normal
    [Arguments(10, MessageLoadDirection.Latest, null, true, null, 0, 1, 9)]         // clamp count to 1
    [Arguments(60, MessageLoadDirection.Latest, null, true, null, 60, 50, 10)]      // clamp count to 50
    [Arguments(10, MessageLoadDirection.Latest, null, false, null, 20, 10, 0)]      // overflowing count read
    [Arguments(10, MessageLoadDirection.Before, 5, true, null, 3, 3, 2)]            // normal
    [Arguments(10, MessageLoadDirection.Before, 5, true, null, 0, 1, 4)]            // clamp count to 1
    [Arguments(60, MessageLoadDirection.Before, 55, true, null, 100, 50, 5)]        // clamp count to 50
    [Arguments(10, MessageLoadDirection.Before, 5, false, null, 50, 5, 0)]          // overflowing count read
    [Arguments(10, MessageLoadDirection.After, 5, null, true, 3, 3, 6)]             // normal
    [Arguments(10, MessageLoadDirection.After, 5, null, true, 0, 1, 6)]             // clamp count to 1
    [Arguments(60, MessageLoadDirection.After, 5, null, true, 100, 50, 6)]          // clamp count to 50
    [Arguments(10, MessageLoadDirection.After, 5, null, false, 50, 4, 6)]           // overflowing count read
    [Arguments(20, MessageLoadDirection.Around, 10, true, true, 10, 11, 5)]         // normal + even amount of count
    [Arguments(20, MessageLoadDirection.Around, 10, true, true, 11, 11, 5)]         // normal + odd amount of count
    [Arguments(50, MessageLoadDirection.Around, 5, false, true, 50, 31, 0)]         // cursor at near the start
    [Arguments(50, MessageLoadDirection.Around, 45, true, false, 50, 30, 20)]       // cursor at near the end
    [Arguments(10, MessageLoadDirection.Around, 5, true, true, 0, 1, 5)]            // clamp count to 1
    [Arguments(60, MessageLoadDirection.Around, 30, true, true, 100, 51, 5)]        // clamp count to 50
    [Arguments(20, MessageLoadDirection.Around, 10, false, false, 50, 20, 0)]       // overflow count read
    public async Task QueryTimelineMessages_ArgumentPositions_ReturnsExpectedResponse(
        int messageCount,
        MessageLoadDirection direction, 
        int? cursorIndex,
        bool? expectedHasBefore,
        bool? expectedHasAfter,
        int count,
        int expectedMessagesCount,
        int expectedStartIndex
    ) {
        (HttpClient client1, HttpClient client2, Guid conversationId) = await QuickSetupDirectConversationScenario();

        List<TimelineMessageDto> allMessages = new(messageCount);
        
        for (int i = 0; i < messageCount; i++) {
            allMessages.Add(await SendMessage(i % 2 == 1 ? client2 : client1, conversationId, body: i.ToString()));
        }
        
        using var response = await client1.GetAsync(QueryHelpers.AddQueryString($"api/conversations/{conversationId}/messages", [
            new KeyValuePair<string, string?>("direction", direction.ToString()),
            new("cursor", cursorIndex == null ? null : allMessages[cursorIndex.Value].Id.ToString()),
            new("count", count.ToString()),
        ]));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<TimelineMessagePage>>(DefaultSerializerOptions);
        apiResponse.Should().NotBeNull();
        apiResponse.Error.Code.Should().BeNullOrEmpty();
        apiResponse.Data.Should().NotBeNull();

        var messagePage = apiResponse.Data;
        messagePage.HasMoreBefore.Should().Be(expectedHasBefore);
        messagePage.HasMoreAfter.Should().Be(expectedHasAfter);

        var messages = messagePage.Messages;
        messages.Should().HaveCount(expectedMessagesCount);
        messages.Select(m => int.Parse(m.Body!)).Should().Equal(Enumerable.Range(expectedStartIndex, expectedMessagesCount));
    }
}
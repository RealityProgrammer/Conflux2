using Conflux.Application.Dto;
using Conflux.Application.Features.Conversation;
using Conflux.Application.Services;
using Conflux.IntegrationTests.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Conflux.IntegrationTests.Features.Conversation;

public sealed class PruneDeletedMessagesTests : IntegrationTestsBase {
    [Test]
    public async Task PruneDeletedMessages_SoftDeletePeriod_NotDeleteMessage() {
        // setup 2 users with conversation between them and a message that got deleted
        (HttpClient client1, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream.Should().NotBeNull();
        
        var message = await SendMessage(client1, conversationId, body: "Hello world", attachments: new List<UploadFile> {
            new("attachment.png", stream),
        });

        await DeleteMessage(client1, conversationId, message.Id);
        
        // act
        using var scope = Factory.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        
        var deletedCount = await sender.Send(new PruneDeletedMessagesCommand(conversationId));
        
        // assert
        // database
        deletedCount.Should().Be(0);
        
        await using var dbContext = await CreateDbContext();

        var messageEntity = await dbContext.Messages
            .Where(m => m.Id == message.Id)
            .Include(m => m.Attachments)
            .SingleAsync();

        messageEntity.DeletedAt.Should().NotBeNull();
        messageEntity.Attachments.Should().ContainSingle();

        // attachments
        var messageMediaService = scope.ServiceProvider.GetRequiredService<IMessageMediaService>();
        (await messageMediaService.HasAttachment(messageEntity.Attachments[0].Id)).Should().BeTrue("soft-delete should not delete attachment objects");
    }
    
    [Test]
    public async Task PruneDeletedMessages_Successful_WipeExpectedObjects() {
        // setup 2 users with conversation between them and a message that got deleted
        (HttpClient client1, _, Guid conversationId) = await QuickSetupDirectConversationScenario();
        
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Conflux.IntegrationTests.Resources.128x128.png");
        stream.Should().NotBeNull();
        
        var message = await SendMessage(client1, conversationId, body: "Hello world", attachments: new List<UploadFile> {
            new("attachment.png", stream),
        });
        
        await DeleteMessage(client1, conversationId, message.Id);
        
        // increase time to be after soft-delete timestamp
        FakeTimeProvider.Advance(PruneDeletedMessagesHandler.SoftDeleteDuration);
        
        // act
        using var scope = Factory.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var deletedCount = await sender.Send(new PruneDeletedMessagesCommand(conversationId));
        
        // assert
        deletedCount.Should().Be(1);
        
        // database
        await using var dbContext = await CreateDbContext();

        var hasMessage = await dbContext.Messages
            .Where(m => m.Id == message.Id)
            .Include(m => m.Attachments)
            .AnyAsync();

        hasMessage.Should().BeFalse("PruneDeletedMessages should delete expired messages");

        var hasAttachment = await dbContext.MediaItems
            .Where(i => i.Id == message.Attachments![0].Id)
            .AnyAsync();

        hasAttachment.Should().BeFalse("PruneDeletedMessages should delete media items of the pruned message");
        
        // attachments
        var messageMediaService = scope.ServiceProvider.GetRequiredService<IMessageMediaService>();
        (await messageMediaService.HasAttachment(message.Attachments![0].Id)).Should().BeFalse("PruneDeletedMessages should delete attachment objects of the pruned message");
    }
}
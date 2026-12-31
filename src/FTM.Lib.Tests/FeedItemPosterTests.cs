using FTM.Lib.Mastodon;

namespace FTM.Lib.Tests;

public class FeedItemPosterTests
{
    [Test]
    public void GetRelevantItems_WithValidNewItems_Should_ReturnItems()
    {
        FeedIdItemId[] processedItems =
        [
            Dummies.FeedIdItemId(),
            Dummies.FeedIdItemId()
        ];

        FeedItem[] items =
        [
            Dummies.FeedItem(),
            Dummies.FeedItem()
        ];

        var feed = Dummies.Feed(items: items);
        var actual = FeedItemPoster.GetRelevantItems(feed, processedItems)
            .OrderBy(item => item.ItemId);

        actual.ShouldBe(items.OrderBy(i => i.ItemId));
    }

    [Test]
    public void GetRelevantItems_WithInvalidItems_Should_ReturnNone()
    {
        FeedItem[] items =
        [
            Dummies.FeedItem(link: null),
            Dummies.FeedItem(title: "", summary: "", content: "")
        ];

        var feed = Dummies.Feed(items: items);
        var actual = FeedItemPoster.GetRelevantItems(feed, []);

        actual.ShouldBeEmpty();
    }

    [Test]
    public void GetRelevantItems_WithExistingItems_Should_ReturnNone()
    {
        FeedIdItemId[] processedItems =
        [
            Dummies.FeedIdItemId(),
            Dummies.FeedIdItemId()
        ];

        var items = processedItems
            .Select(x => Dummies.FeedItem(x.FeedId, x.ItemId))
            .ToArray();

        var feed = Dummies.Feed(items: items);
        var actual = FeedItemPoster.GetRelevantItems(feed, processedItems);

        actual.ShouldBeEmpty();
    }

    [Test]
    public async Task ProcessFeed_HappyPath()
    {
        var savePostFeedId = "";
        var savePostItemId = "";
        var savePostStatusId = "";
        var saveFeedTitle = "";

        const string postStatusId = "status-id";

        var item = Dummies.FeedItem("feed-id", "item-id");
        var feed = Dummies.Feed("feed-id", title: "Best feed ever", items: [item]);
        var context = Dummies.WorkerContext(Dummies.FeedConfiguration());

        await FeedItemPoster.ProcessFeed(feed, [], SavePost, PostStatus, context);

        savePostFeedId.ShouldBe(feed.Id);
        savePostItemId.ShouldBe(item.ItemId);
        savePostStatusId.ShouldBe(postStatusId);
        saveFeedTitle.ShouldBe("Best feed ever");

        Task SavePost(string feedId, string itemId, string statusId, string? feedTitle)
        {
            savePostFeedId = feedId;
            savePostItemId = itemId;
            savePostStatusId = statusId;
            saveFeedTitle = feedTitle;
            return Task.CompletedTask;
        }

        static Task<string> PostStatus(MastodonStatus status, WorkerContext _, CancellationToken __)
            => Task.FromResult(postStatusId);
    }

    [Test]
    public async Task ProcessFeed_WithTooDeeplyNestedHtml_Should_SkipItemAndPostOthers()
    {
        var postedStatuses = new List<string>();
        var savedItemIds = new List<string>();

        FeedItem[] items =
        [
            Dummies.FeedItem(itemId: "item-3", title: "Title 3"),
            Dummies.FeedItem(itemId: "item-2", title: "Title 2", summary: Dummies.NestedHtml(depth: 1_000)),
            Dummies.FeedItem(itemId: "item-1", title: "Title 1")
        ];

        var feed = Dummies.Feed(items: items);
        var context = Dummies.WorkerContext(Dummies.FeedConfiguration());

        await FeedItemPoster.ProcessFeed(feed, [], SavePost, PostStatus, context);

        postedStatuses.Count.ShouldBe(2);
        postedStatuses[0].ShouldContain("Title 1");
        postedStatuses[1].ShouldContain("Title 3");
        savedItemIds.ShouldBe(["item-1", "item-3"]);

        Task SavePost(string feedId, string itemId, string statusId, string? feedTitle)
        {
            savedItemIds.Add(itemId);
            return Task.CompletedTask;
        }

        Task<string> PostStatus(MastodonStatus status, WorkerContext _, CancellationToken __)
        {
            postedStatuses.Add(status.Status);
            return Task.FromResult("status-id");
        }
    }

    [Test]
    public async Task ProcessFeed_WithRateLimit_Should_StopPostingAndThrow()
    {
        var postedStatuses = new List<string>();
        var savedItemIds = new List<string>();

        FeedItem[] items =
        [
            Dummies.FeedItem(itemId: "item-3", title: "Title 3"),
            Dummies.FeedItem(itemId: "item-2", title: "Title 2"),
            Dummies.FeedItem(itemId: "item-1", title: "Title 1")
        ];

        var feed = Dummies.Feed(items: items);
        var context = Dummies.WorkerContext(Dummies.FeedConfiguration());

        await Should.ThrowAsync<RateLimitException>(() =>
            FeedItemPoster.ProcessFeed(feed, [], SavePost, PostStatus, context));

        postedStatuses.Count.ShouldBe(2);
        postedStatuses[0].ShouldContain("Title 1");
        postedStatuses[1].ShouldContain("Title 2");
        savedItemIds.ShouldBe(["item-1"]);

        Task SavePost(string feedId, string itemId, string statusId, string? feedTitle)
        {
            savedItemIds.Add(itemId);
            return Task.CompletedTask;
        }

        Task<string> PostStatus(MastodonStatus status, WorkerContext _, CancellationToken __)
        {
            postedStatuses.Add(status.Status);
            return postedStatuses.Count == 2
                ? throw new RateLimitException()
                : Task.FromResult("status-id");
        }
    }
}
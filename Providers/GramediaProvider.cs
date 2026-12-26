using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Gramedia.Providers;

/// <summary>
/// Retrieves book metadata and cover images from Gramedia.
/// </summary>
public sealed class GramediaProvider : IRemoteMetadataProvider<Book, BookInfo>, IRemoteImageProvider
{
    private const string SearchEndpoint =
        "https://api-service.gramedia.com/api/v2/public/search-result-product?is_available_only=true&keyword={0}&page=1&size=5";
    private const string DetailEndpoint =
        "https://api-service.gramedia.com/api/v2/public/product-detail-variants/{0}";
    private const string ProviderId = "Gramedia";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<GramediaProvider> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="GramediaProvider"/> class.
    /// </summary>
    public GramediaProvider(IHttpClientFactory httpClientFactory, ILogger<GramediaProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => "Gramedia";

    /// <inheritdoc />
    public async Task<IEnumerable<RemoteSearchResult>> GetSearchResults(
        BookInfo searchInfo,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(searchInfo.Name))
        {
            return Array.Empty<RemoteSearchResult>();
        }

        var products = await SearchProducts(searchInfo.Name, cancellationToken).ConfigureAwait(false);
        return products
            .Where(product => !string.IsNullOrWhiteSpace(product.Slug) && !string.IsNullOrWhiteSpace(product.Title))
            .Select(product => new RemoteSearchResult
            {
                Name = product.Title,
                ImageUrl = product.Image,
                SearchProviderName = Name,
                ProviderIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [ProviderId] = product.Slug!
                }
            })
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<MetadataResult<Book>> GetMetadata(BookInfo info, CancellationToken cancellationToken)
    {
        var result = new MetadataResult<Book>();
        var slug = GetProviderSlug(info);
        var searchProduct = default(SearchProduct);

        if (!string.IsNullOrWhiteSpace(info.Name))
        {
            var products = await SearchProducts(info.Name, cancellationToken).ConfigureAwait(false);
            searchProduct = string.IsNullOrWhiteSpace(slug)
                ? products.FirstOrDefault()
                : products.FirstOrDefault(product =>
                    string.Equals(product.Slug, slug, StringComparison.OrdinalIgnoreCase));
            slug ??= searchProduct?.Slug;
        }

        if (string.IsNullOrWhiteSpace(slug))
        {
            return result;
        }

        var variants = await GetProductDetails(slug, cancellationToken).ConfigureAwait(false);
        var variant = variants.FirstOrDefault();
        if (variant is null)
        {
            return result;
        }

        var title = FirstNonEmpty(variant.Title, searchProduct?.Title, info.Name);
        var book = new Book { Name = title };
        book.ProviderIds[ProviderId] = slug;

        var people = new List<PersonInfo>();
        var author = searchProduct?.Author;
        if (!string.IsNullOrWhiteSpace(author))
        {
            people.Add(new PersonInfo { Name = author, Type = PersonKind.Author });
        }

        var isbn = FirstNonEmpty(variant.Isbn, FindSpecification(variant, "ISBN"), searchProduct?.Isbn);
        if (!string.IsNullOrWhiteSpace(isbn))
        {
            book.ProviderIds["ISBN"] = isbn;
        }

        var publicationDate = FindSpecification(variant, "Tanggal Terbit");
        if (TryParsePublicationDate(publicationDate, out var date))
        {
            book.PremiereDate = date;
            book.ProductionYear = date.Year;
        }

        result.Item = book;
        result.People = people;
        result.HasMetadata = true;
        return result;
    }

    /// <inheritdoc />
    public bool Supports(BaseItem item)
    {
        return item is Book;
    }

    /// <inheritdoc />
    public IEnumerable<ImageType> GetSupportedImages(BaseItem item)
    {
        return Supports(item) ? new[] { ImageType.Primary } : Array.Empty<ImageType>();
    }

    /// <inheritdoc />
    public async Task<IEnumerable<RemoteImageInfo>> GetImages(BaseItem item, CancellationToken cancellationToken)
    {
        if (item is not Book book || string.IsNullOrWhiteSpace(book.Name))
        {
            return Array.Empty<RemoteImageInfo>();
        }

        var products = await SearchProducts(book.Name, cancellationToken).ConfigureAwait(false);
        book.ProviderIds.TryGetValue(ProviderId, out var slug);
        var product = string.IsNullOrWhiteSpace(slug)
            ? products.FirstOrDefault()
            : products.FirstOrDefault(candidate =>
                string.Equals(candidate.Slug, slug, StringComparison.OrdinalIgnoreCase));

        if (string.IsNullOrWhiteSpace(product?.Image))
        {
            return Array.Empty<RemoteImageInfo>();
        }

        return new[]
        {
            new RemoteImageInfo
            {
                ProviderName = Name,
                Url = product.Image,
                Type = ImageType.Primary
            }
        };
    }

    /// <inheritdoc />
    public async Task<HttpResponseMessage> GetImageResponse(string url, CancellationToken cancellationToken)
    {
        using var httpClient = _httpClientFactory.CreateClient(PluginServiceRegistrator.HttpClientName);
        return await httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<T>> GetData<T>(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var httpClient = _httpClientFactory.CreateClient(PluginServiceRegistrator.HttpClientName);
            using var response = await httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Gramedia request failed with status {StatusCode}: {Url}", response.StatusCode, url);
                return new List<T>();
            }

            var envelope = await response.Content
                .ReadFromJsonAsync<ApiEnvelope<List<T>>>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);
            if (envelope is null || envelope.Code is not "success" || envelope.Data is null)
            {
                _logger.LogWarning("Gramedia returned an invalid response for {Url}", url);
                return new List<T>();
            }

            return envelope.Data;
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Gramedia request failed: {Url}", url);
            return new List<T>();
        }
        catch (JsonException exception)
        {
            _logger.LogError(exception, "Could not parse Gramedia response: {Url}", url);
            return new List<T>();
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Gramedia request timed out: {Url}", url);
            return new List<T>();
        }
    }

    private Task<List<SearchProduct>> SearchProducts(string title, CancellationToken cancellationToken)
    {
        var url = string.Format(
            CultureInfo.InvariantCulture,
            SearchEndpoint,
            WebUtility.UrlEncode(title));
        return GetData<SearchProduct>(url, cancellationToken);
    }

    private Task<List<ProductVariant>> GetProductDetails(string slug, CancellationToken cancellationToken)
    {
        var url = string.Format(
            CultureInfo.InvariantCulture,
            DetailEndpoint,
            Uri.EscapeDataString(slug));
        return GetData<ProductVariant>(url, cancellationToken);
    }

    private static string? GetProviderSlug(BookInfo info)
    {
        return info.ProviderIds.TryGetValue(ProviderId, out var slug) ? slug : null;
    }

    private static string? FindSpecification(ProductVariant variant, string label)
    {
        return variant.Specifications?
            .FirstOrDefault(specification => string.Equals(
                specification.Label,
                label,
                StringComparison.OrdinalIgnoreCase))
            ?.Value;
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
    }

    private static bool TryParsePublicationDate(string? value, out DateTime date)
    {
        return DateTime.TryParse(
            value,
            CultureInfo.GetCultureInfo("id-ID"),
            DateTimeStyles.AllowWhiteSpaces,
            out date);
    }

    private sealed class ApiEnvelope<T>
    {
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("data")]
        public T? Data { get; set; }
    }

    private sealed class SearchProduct
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("slug")]
        public string? Slug { get; set; }

        [JsonPropertyName("author")]
        public string? Author { get; set; }

        [JsonPropertyName("image")]
        public string? Image { get; set; }

        [JsonPropertyName("isbn")]
        public string? Isbn { get; set; }
    }

    private sealed class ProductVariant
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("isbn")]
        public string? Isbn { get; set; }

        [JsonPropertyName("specifications")]
        public List<ProductSpecification>? Specifications { get; set; }
    }

    private sealed class ProductSpecification
    {
        [JsonPropertyName("label")]
        public string? Label { get; set; }

        [JsonPropertyName("value")]
        public string? Value { get; set; }
    }
}

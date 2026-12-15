using System.Collections.ObjectModel;
using System.Net;
using APEStudentAI.BusinessLogic;
using APEStudentAI.BusinessLogic.Models;

namespace APEStudentAI.App.Views;

[QueryProperty(nameof(DrillId), "drillId")]
public partial class DrillDetailsPage : ContentPage
{
    private readonly IActivityService _activityService;
    private Drill? _drill;
    public string DrillId { get; set; } = string.Empty;
    public Drill? Drill
    {
        get => _drill;
        private set
        {
            _drill = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasVideo));
            OnPropertyChanged(nameof(VideoSource));
            OnPropertyChanged(nameof(DrillImage));
            OnPropertyChanged(nameof(IsDrillImageAnimated));
            OnPropertyChanged(nameof(HasDrillImage));
            OnPropertyChanged(nameof(HasNoDrillImage));
        }
    }
    public bool HasVideo => GetVideoUri() is not null && !IsGifUrl(Drill?.VideoUrl);
    public HtmlWebViewSource? VideoSource => HasVideo
        ? new HtmlWebViewSource { Html = CreateVideoHtml(Drill!.VideoUrl!.Trim()) }
        : null;
    public bool HasDrillImage => !HasVideo && DrillImage is not null;
    public bool HasNoDrillImage => !HasVideo && !HasDrillImage;
    public bool IsDrillImageAnimated => IsGifUrl(Drill?.VideoUrl) || IsGifUrl(Drill?.ImageUrl);
    public ImageSource? DrillImage
    {
        get
        {
            // Some records put an animated GIF in video_url. Render it through
            // MAUI's Image control so the animation plays instead of treating
            // it as a video stream.
            var imageUrl = (IsGifUrl(Drill?.VideoUrl) ? Drill?.VideoUrl : Drill?.ImageUrl)?.Trim();
            if (string.IsNullOrWhiteSpace(imageUrl))
            {
                return null;
            }

            // Database image_url values are normally web URLs. Also allow a
            // bundled/local image path so existing records can use app assets.
            return Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                ? ImageSource.FromUri(new Uri(NormalizeImageUrl(imageUrl)))
                : ImageSource.FromFile(imageUrl);
        }
    }

    private static bool IsGifUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (TryGetGoogleDriveFileId(value, out _))
        {
            return true;
        }

        var path = Uri.TryCreate(value, UriKind.Absolute, out var uri)
            ? uri.AbsolutePath
            : value;
        return Path.GetExtension(path).Equals(".gif", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeImageUrl(string imageUrl)
    {
        if (!TryGetGoogleDriveFileId(imageUrl, out var fileId) ||
            !Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri))
        {
            return imageUrl;
        }

        var directUrl = $"https://drive.google.com/uc?export=view&id={Uri.EscapeDataString(fileId)}";
        var resourceKey = uri.Query.TrimStart('?').Split('&')
            .Select(part => part.Split('=', 2))
            .FirstOrDefault(pair => pair.Length == 2 && pair[0] == "resourcekey")?[1];
        return string.IsNullOrWhiteSpace(resourceKey)
            ? directUrl
            : $"{directUrl}&resourcekey={Uri.EscapeDataString(Uri.UnescapeDataString(resourceKey))}";
    }

    private static bool TryGetGoogleDriveFileId(string value, out string fileId)
    {
        fileId = string.Empty;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            !uri.Host.Equals("drive.google.com", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var pathParts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var fileIndex = Array.FindIndex(pathParts, part => part.Equals("d", StringComparison.OrdinalIgnoreCase));
        if (fileIndex >= 0 && fileIndex + 1 < pathParts.Length)
        {
            fileId = pathParts[fileIndex + 1];
        }
        else if (uri.AbsolutePath.Equals("/open", StringComparison.OrdinalIgnoreCase) ||
                 uri.AbsolutePath.Equals("/uc", StringComparison.OrdinalIgnoreCase))
        {
            fileId = uri.Query.TrimStart('?').Split('&')
                .Select(part => part.Split('=', 2))
                .FirstOrDefault(pair => pair.Length == 2 && pair[0] == "id")?[1] ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(fileId))
        {
            return false;
        }

        fileId = Uri.UnescapeDataString(fileId);
        return true;
    }
    public ObservableCollection<DrillStep> Steps { get; } = [];

    public DrillDetailsPage(IActivityService activityService)
    {
        InitializeComponent();
        Shell.SetBackButtonBehavior(this, new BackButtonBehavior
        {
            Command = new Command(async () => await NavigateBackOnePageAsync())
        });
        _activityService = activityService;
        BindingContext = this;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!int.TryParse(DrillId, out var drillId))
        {
            return;
        }

        Drill = await _activityService.GetDrillAsync(drillId);
        Steps.Clear();
        if (Drill is not null)
        {
            for (var i = 0; i < Drill.Steps.Count; i++)
            {
                Steps.Add(new DrillStep(i + 1, Drill.Steps[i]));
            }
        }
    }

    private Uri? GetVideoUri()
    {
        var videoUrl = Drill?.VideoUrl?.Trim();
        return Uri.TryCreate(videoUrl, UriKind.Absolute, out var videoUri) &&
               (videoUri.Scheme == Uri.UriSchemeHttp || videoUri.Scheme == Uri.UriSchemeHttps)
            ? videoUri
            : null;
    }

    private static string CreateVideoHtml(string videoUrl)
    {
        var uri = new Uri(videoUrl);
        var embedUrl = GetYouTubeEmbedUrl(uri);
        var safeUrl = WebUtility.HtmlEncode(embedUrl ?? videoUrl);
        var player = embedUrl is not null
            ? $"<iframe src=\"{safeUrl}\" allow=\"accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share\" allowfullscreen></iframe>"
            : $"<video src=\"{safeUrl}\" controls playsinline webkit-playsinline preload=\"metadata\"></video>";

        return $"<!doctype html><html><head><meta name=\"viewport\" content=\"width=device-width, initial-scale=1, maximum-scale=1\"><style>html,body{{margin:0;width:100%;height:100%;background:#111;overflow:hidden}}video,iframe{{width:100%;height:100%;border:0;display:block}}video{{object-fit:contain}}</style></head><body>{player}</body></html>";
    }

    private static string? GetYouTubeEmbedUrl(Uri uri)
    {
        string? videoId = null;
        if (uri.Host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase))
        {
            videoId = uri.AbsolutePath.Trim('/').Split('/').FirstOrDefault();
        }
        else if (uri.Host.EndsWith("youtube.com", StringComparison.OrdinalIgnoreCase) ||
                 uri.Host.EndsWith("youtube-nocookie.com", StringComparison.OrdinalIgnoreCase))
        {
            if (uri.AbsolutePath.Equals("/watch", StringComparison.OrdinalIgnoreCase))
            {
                videoId = uri.Query.TrimStart('?').Split('&')
                    .Select(part => part.Split('=', 2))
                    .FirstOrDefault(pair => pair.Length == 2 && pair[0] == "v")?[1];
            }
            else if (uri.AbsolutePath.StartsWith("/embed/", StringComparison.OrdinalIgnoreCase) ||
                     uri.AbsolutePath.StartsWith("/shorts/", StringComparison.OrdinalIgnoreCase))
            {
                videoId = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            }
        }
        else if (uri.Host.EndsWith("vimeo.com", StringComparison.OrdinalIgnoreCase))
        {
            videoId = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .LastOrDefault(part => part.All(char.IsDigit));
            if (!string.IsNullOrWhiteSpace(videoId))
            {
                return $"https://player.vimeo.com/video/{Uri.EscapeDataString(videoId)}";
            }
        }

        return string.IsNullOrWhiteSpace(videoId)
            ? null
            : $"https://www.youtube-nocookie.com/embed/{Uri.EscapeDataString(videoId)}";
    }

    private async Task NavigateBackOnePageAsync()
    {
        await Shell.Current.GoToAsync("..");
    }

    public sealed record DrillStep(int Number, string Text);
}

using System.Diagnostics;
using APEStudentAI.BusinessLogic;
using APEStudentAI.BusinessLogic.Models;
using IDatabase = Client_App.Models.IDatabase;
using LessonPlan = Client_App.Models.LessonPlan;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;

namespace APEStudentAI.App.Views;

public class Sprint1CatalogPage : ContentPage, IQueryAttributable
{
    private readonly string _defaultSection;
    private readonly IActivityService? _activityService;
    private readonly IDatabase? _database;
    private IReadOnlyList<LessonPlan> _lessonPlans = [];
    private bool _hasLoadedLessonPlans;
    private bool _isLoadingLessonPlans;
    private bool _lessonPlansLoadFailed;
    private LessonPlan? _lessonPlan;
    private string _section;
    private bool _lockedLessonPlansOnly;
    private string _category = string.Empty;
    private string _item = string.Empty;
    private int? _equipmentActivityId;
    private EquipmentModification? _equipmentModification;
    private IReadOnlyList<CatalogItem> _equipmentItems = [];
    private bool _hasLoadedEquipment;
    private bool _isLoadingEquipment;
    private bool _equipmentLoadFailed;

    public Sprint1CatalogPage() : this("activities")
    {
    }

    public Sprint1CatalogPage(IDatabase database) : this("activities", database: database)
    {
    }

    internal Sprint1CatalogPage(string defaultSection, IActivityService? activityService = null, IDatabase? database = null)
    {
        _defaultSection = defaultSection;
        _section = defaultSection;
        _activityService = activityService;
        _database = database;
        Shell.SetNavBarIsVisible(this, false);
        BuildPage();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _section = query.TryGetValue("section", out var section) ? section?.ToString() ?? _defaultSection : _defaultSection;
        _lockedLessonPlansOnly = query.TryGetValue("lockedOnly", out var lockedOnly)
            && bool.TryParse(lockedOnly?.ToString(), out var isLockedOnly)
            && isLockedOnly;
        _category = query.TryGetValue("category", out var category) ? category?.ToString() ?? string.Empty : string.Empty;
        _item = query.TryGetValue("item", out var item) ? item?.ToString() ?? string.Empty : string.Empty;
        _equipmentActivityId = query.TryGetValue("activityId", out var activityId) && activityId is int id ? id : null;
        _equipmentModification = query.TryGetValue("modification", out var modification) ? modification as EquipmentModification : null;
        _lessonPlan = query.TryGetValue("lessonPlan", out var lessonPlan) ? lessonPlan as LessonPlan : null;
        BuildPage();
    }

    private bool IsEquipmentList => _section is "equipment" or nameof(EquipmentModificationSelectionPage);
    private bool IsLessonExperience => _section is "lessons" or "lessonDetails";

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (IsEquipmentList && !_hasLoadedEquipment)
        {
            await LoadEquipmentAsync();
        }
        else if (_section == "lessons" && !_hasLoadedLessonPlans)
        {
            await LoadLessonPlansAsync();
        }
    }

    private async Task LoadEquipmentAsync()
    {
        if (_activityService is not { } activityService || _isLoadingEquipment)
        {
            return;
        }

        _isLoadingEquipment = true;
        _equipmentLoadFailed = false;
        BuildPage();

        try
        {
            string schoolLevel = GetSchoolLevelInfo().Name;
            if (_section == "equipment")
            {
                var activities = await activityService.GetEquipmentModificationActivitiesAsync(schoolLevel);
                _equipmentItems = activities.Select(activity => new CatalogItem(
                    activity.Name, activity.ModificationNames, string.Empty, "#FFFFFF",
                    GetEquipmentImage(activity.ImageUrl), ActivityId: activity.Id)).ToArray();
            }
            else if (_equipmentActivityId is int activityId)
            {
                var modifications = await activityService.GetEquipmentModificationsAsync(activityId, schoolLevel);
                _equipmentItems = modifications.Select(modification => new CatalogItem(
                    modification.Name, modification.Description ?? string.Empty, string.Empty, "#FFFFFF",
                    GetEquipmentImage(modification.ImageUrl), Modification: modification)).ToArray();
            }

            _hasLoadedEquipment = true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _equipmentLoadFailed = true;
        }
        finally
        {
            _isLoadingEquipment = false;
            BuildPage();
        }
    }

    private async Task LoadLessonPlansAsync()
    {
        if (_database is null || _isLoadingLessonPlans)
        {
            _lessonPlansLoadFailed = _database is null;
            BuildPage();
            return;
        }

        _isLoadingLessonPlans = true;
        _lessonPlansLoadFailed = false;
        BuildPage();

        try
        {
            var selectedSchoolLevel = NormalizeLessonSchoolLevel(
                Preferences.Get(StudentHomePage.SchoolLevelPreferenceKey, "Elementary School"));
            var lessonPlans = (await _database.GetLessonPlansAsync())
                .Where(plan => string.Equals(
                    NormalizeLessonSchoolLevel(plan.SchoolLevel),
                    selectedSchoolLevel,
                    StringComparison.OrdinalIgnoreCase));

            _lessonPlans = lessonPlans
                .OrderBy(plan => plan.Title, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            _hasLoadedLessonPlans = true;
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            _lessonPlansLoadFailed = true;
        }
        finally
        {
            _isLoadingLessonPlans = false;
            BuildPage();
        }
    }

    private void BuildPage()
    {
        BackgroundColor = IsLessonExperience ? Color.FromArgb("#F4F2E8") : Color.FromArgb("#F5F7FA");
        Title = GetPageTitle();

        var root = new Grid
        {
            RowDefinitions = new RowDefinitionCollection
            {
                new(GridLength.Auto),
                new(GridLength.Star)
            }
        };
        root.Add(CreateHeader(), 0, 0);

        var body = new VerticalStackLayout
        {
            Padding = IsLessonExperience ? new Thickness(18, 18, 18, 28) : new Thickness(18, 12, 18, 22),
            Spacing = IsLessonExperience ? 16 : 14,
            MaximumWidthRequest = IsLessonExperience ? 820 : double.PositiveInfinity,
            HorizontalOptions = IsLessonExperience ? LayoutOptions.Center : LayoutOptions.Fill
        };

        if (_section == "activities")
        {

            body.Children.Add(CreateSchoolLevelBanner());
        }

        if (_section is "drillDetails" or nameof(EquipmentDetails) or "supportDetail" or "lessonDetails")
        {
            BuildDetail(body);
        }
        else
        {
            body.Children.Add(new Label
            {
                Text = GetSectionSubtitle(),
                FontSize = _section == "lessons" ? 14 : 15,
                TextColor = _section == "lessons" ? Color.FromArgb("#456358") : Color.FromArgb("#667085"),
                HorizontalTextAlignment = _section == "lessons" ? TextAlignment.Start : TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 4)
            });

            var searchBar = new SearchBar
            {
                Placeholder = GetSearchPlaceholder(),
                IsEnabled = !IsEquipmentList || _hasLoadedEquipment,
                BackgroundColor = _section == "lessons" ? Colors.Transparent : Colors.White,
                TextColor = _section == "lessons" ? Color.FromArgb("#18352B") : Color.FromArgb("#243B53"),
                PlaceholderColor = _section == "lessons" ? Color.FromArgb("#52665B") : Color.FromArgb("#7B8794"),
                CancelButtonColor = _section == "lessons" ? Color.FromArgb("#245B47") : Color.FromArgb("#7B8794"),
                MinimumHeightRequest = _section == "lessons" ? 48 : -1,
                Margin = new Thickness(0, 0, 0, 2)
            };
            if (_section == "lessons")
            {
                body.Children.Add(new Border
                {
                    BackgroundColor = Color.FromArgb("#FFFEF7"),
                    Stroke = Color.FromArgb("#D5E3D7"),
                    StrokeThickness = 1,
                    StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) },
                    Padding = new Thickness(5, 0),
                    Content = searchBar
                });
            }
            else
            {
                body.Children.Add(searchBar);
            }

            var cards = new List<(Border Card, CatalogItem Item)>();
            foreach (var catalogItem in GetItems())
            {
                var card = CreateCard(catalogItem);
                cards.Add((card, catalogItem));
                body.Children.Add(card);
            }

            if (IsEquipmentList && cards.Count == 0)
            {
                AddEquipmentListStatus(body);
            }
            else if (_section == "lessons" && cards.Count == 0)
            {
                AddLessonPlansListStatus(body);
            }

            searchBar.TextChanged += (_, args) =>
            {
                var searchText = args.NewTextValue?.Trim() ?? string.Empty;
                foreach (var (card, catalogItem) in cards)
                {
                    card.IsVisible = string.IsNullOrWhiteSpace(searchText)
                        || catalogItem.Title.Contains(searchText, StringComparison.OrdinalIgnoreCase)
                        || catalogItem.Description.Contains(searchText, StringComparison.OrdinalIgnoreCase)
                        || catalogItem.LessonPlan is { } plan &&
                            (plan.Category.Contains(searchText, StringComparison.OrdinalIgnoreCase)
                            || plan.Objectives.Contains(searchText, StringComparison.OrdinalIgnoreCase));
                }
            };
        }

        var scrollView = new ScrollView { Content = body };
        root.Add(scrollView, 0, 1);

        if (_section == "equipment")
        {
            root.SafeAreaEdges = new SafeAreaEdges(
            SafeAreaRegions.Container,
            SafeAreaRegions.Container,
            SafeAreaRegions.Container,
            SafeAreaRegions.None);
            root.RowDefinitions.Add(new RowDefinition(72));
            root.Add(StudentHomePage.CreateBottomNavigation($"//StudentSection/{StudentRoutes.Selection}", showSections: false), 0, 2);
        }

        Content = root;
    }

    private void AddEquipmentListStatus(VerticalStackLayout body)
    {
        body.Children.Add(new Label
        {
            Text = _equipmentLoadFailed ? "Couldn’t load equipment modifications."
                : _hasLoadedEquipment ? "No equipment modifications are available."
                : "Loading equipment modifications…",
            TextColor = Color.FromArgb("#667085"),
            HorizontalTextAlignment = TextAlignment.Center
        });

        if (_equipmentLoadFailed)
        {
            var retryButton = new Button { Text = "Try again", HorizontalOptions = LayoutOptions.Center };
            retryButton.Clicked += async (_, _) => await LoadEquipmentAsync();
            body.Children.Add(retryButton);
        }
    }

    private void AddLessonPlansListStatus(VerticalStackLayout body)
    {
        var isLoading = _isLoadingLessonPlans;
        var hasFailed = _lessonPlansLoadFailed;
        var statusContent = new VerticalStackLayout
        {
            Spacing = 12,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Center
        };

        if (isLoading)
        {
            statusContent.Children.Add(new ActivityIndicator
            {
                IsRunning = true,
                Color = Color.FromArgb("#216A50"),
                HorizontalOptions = LayoutOptions.Center
            });
        }

        statusContent.Children.Add(new Label
        {
            Text = hasFailed ? "Couldn’t load lesson plans."
                : isLoading ? "Loading lesson plans…"
                : _lockedLessonPlansOnly
                    ? "No completed lesson plans are available for this school level."
                    : "No lesson plans are available.",
            FontSize = 15,
            FontAttributes = hasFailed ? FontAttributes.Bold : FontAttributes.None,
            TextColor = hasFailed ? Color.FromArgb("#8F3F31") : Color.FromArgb("#244F3C"),
            HorizontalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.WordWrap
        });

        if (hasFailed)
        {
            var retryButton = new Button
            {
                Text = "Try again",
                HorizontalOptions = LayoutOptions.Center,
                BackgroundColor = Color.FromArgb("#216A50"),
                TextColor = Colors.White,
                FontAttributes = FontAttributes.Bold,
                CornerRadius = 12,
                MinimumHeightRequest = 48,
                Padding = new Thickness(20, 10)
            };
            retryButton.Clicked += async (_, _) => await LoadLessonPlansAsync();
            statusContent.Children.Add(retryButton);
        }

        body.Children.Add(new Border
        {
            BackgroundColor = Color.FromArgb("#FFFEF7"),
            Stroke = hasFailed ? Color.FromArgb("#E7C6B8") : Color.FromArgb("#D5E3D7"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(18) },
            Padding = new Thickness(18),
            Content = statusContent
        });
    }

    private View CreateHeader()
    {
        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new(54), new(GridLength.Star), new(54) },
            Padding = IsLessonExperience ? new Thickness(12, 8) : new Thickness(10, 8),
            BackgroundColor = IsLessonExperience ? Color.FromArgb("#1C4D3A") : Colors.White
        };
        var backButton = new Button
        {
            Text = "‹",
            FontSize = 38,
            TextColor = IsLessonExperience ? Color.FromArgb("#FFF8E6") : Color.FromArgb("#243B53"),
            BackgroundColor = Colors.Transparent,
            Padding = new Thickness(4, 0),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center
        };
        if (IsLessonExperience)
        {
            SemanticProperties.SetDescription(backButton, _section == "lessonDetails" ? "Back to lesson plans" : "Back to previous screen");
            SemanticProperties.SetHint(backButton, "Returns to the previous screen.");
        }

        backButton.Clicked += async (_, _) =>
        {
            if (IsLessonExperience)
            {
                await backButton.ScaleToAsync(0.92, 60, Easing.CubicOut);
                await backButton.ScaleToAsync(1, 80, Easing.CubicOut);
            }

            await Shell.Current.GoToAsync("..");
        };
        header.Add(backButton, 0, 0);
        header.Add(new Label
        {
            Text = GetPageTitle(),
            FontSize = 19,
            FontAttributes = FontAttributes.Bold,
            TextColor = IsLessonExperience ? Color.FromArgb("#FFF8E6") : Color.FromArgb("#111111"),
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation
        }, 1, 0);
        return header;
    }

    private Border CreateLessonPlanCard(CatalogItem item)
    {
        var plan = item.LessonPlan;
        var accentColor = GetLessonAccentColor(plan);
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new(5), new(72), new(GridLength.Star) },
            ColumnSpacing = 10,
            Padding = new Thickness(12),
            MinimumHeightRequest = 112
        };
        row.Add(new BoxView
        {
            BackgroundColor = accentColor,
            WidthRequest = 5,
            VerticalOptions = LayoutOptions.Fill
        }, 0, 0);

        View thumbnailContent = string.IsNullOrWhiteSpace(item.Image)
            ? new Label
            {
                Text = GetLessonIcon(plan),
                FontSize = 38,
                TextColor = accentColor,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            }
            : new Image
            {
                Source = item.Image,
                Aspect = Aspect.AspectFill,
                IsAnimationPlaying = true
            };

        row.Add(new Border
        {
            BackgroundColor = Color.FromArgb("#E2F0E7"),
            Stroke = Color.FromArgb("#C6DCCB"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) },
            WidthRequest = 72,
            MinimumHeightRequest = 72,
            MaximumHeightRequest = 120,
            VerticalOptions = LayoutOptions.Center,
            Content = thumbnailContent
        }, 1, 0);

        var details = new VerticalStackLayout
        {
            Spacing = 7,
            VerticalOptions = LayoutOptions.Center
        };
        details.Children.Add(new Label
        {
            Text = item.Title,
            FontSize = 19,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#18352B"),
            LineBreakMode = LineBreakMode.WordWrap
        });
        if (plan is not null && !string.IsNullOrWhiteSpace(plan.Activity))
        {
            details.Children.Add(new Label
            {
                Text = plan.Activity,
                FontSize = 14,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb("#28684F"),
                LineBreakMode = LineBreakMode.WordWrap
            });
        }

        var chips = new FlexLayout
        {
            Direction = FlexDirection.Row,
            Wrap = FlexWrap.Wrap,
            AlignItems = FlexAlignItems.Start,
            AlignContent = FlexAlignContent.Start,
            JustifyContent = FlexJustify.Start
        };
        if (plan is not null)
        {
            chips.Children.Add(CreateLessonChip(plan.Category, "#E5F0E6", "#245B47"));
            chips.Children.Add(CreateLessonChip(plan.SchoolLevel, "#DCECF3", "#315D70"));
            chips.Children.Add(CreateLessonChip(GetLessonGradeLabel(plan.GradeLevel), "#FFF1B8", "#5C4A13"));
            chips.Children.Add(CreateLessonChip($"{plan.DurationMinutes} min", "#FBE9E2", "#874837"));
            if (plan.Locked)
            {
                chips.Children.Add(CreateLessonChip("Completed", "#E5F0E6", "#245B47"));
            }
        }
        details.Children.Add(chips);
        if (plan is not null)
        {
            details.Children.Add(new Label
            {
                Text = $"Scheduled {plan.ScheduledDate.ToString("MMM d, yyyy")}",
                FontSize = 13,
                TextColor = Color.FromArgb("#3F5A4C"),
                LineBreakMode = LineBreakMode.WordWrap
            });
        }
        else
        {
            details.Children.Add(new Label
            {
                Text = item.Description,
                FontSize = 13,
                TextColor = Color.FromArgb("#3F5A4C"),
                LineBreakMode = LineBreakMode.WordWrap
            });
        }
        row.Add(details, 2, 0);

        var card = new Border
        {
            BackgroundColor = Color.FromArgb("#FFFEF7"),
            Stroke = Color.FromArgb("#D5E3D7"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(18) },
            Content = row
        };
        SemanticProperties.SetDescription(card, plan is null
            ? item.Title
            : $"{item.Title}. {plan.Activity}. {plan.Category}. {plan.SchoolLevel}. {GetLessonGradeLabel(plan.GradeLevel)}. {plan.DurationMinutes} minutes. Scheduled {plan.ScheduledDate.ToString("MMMM d, yyyy")}.{(plan.Locked ? " Completed." : string.Empty)}");
        SemanticProperties.SetHint(card, "Opens this lesson plan in view-only mode.");

        var isOpening = false;
        var tapGesture = new TapGestureRecognizer();
        tapGesture.Tapped += async (_, _) =>
        {
            if (isOpening)
            {
                return;
            }

            isOpening = true;
            try
            {
                await card.ScaleToAsync(0.98, 70, Easing.CubicOut);
                await card.ScaleToAsync(1, 90, Easing.CubicOut);
                await OpenItemAsync(item);
            }
            finally
            {
                isOpening = false;
            }
        };
        card.GestureRecognizers.Add(tapGesture);
        return card;
    }

    private static Border CreateLessonChip(string text, string backgroundColor, string textColor)
    {
        return new Border
        {
            BackgroundColor = Color.FromArgb(backgroundColor),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(10) },
            Padding = new Thickness(9, 6),
            Margin = new Thickness(0, 2, 6, 2),
            Content = new Label
            {
                Text = text,
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb(textColor),
                LineBreakMode = LineBreakMode.WordWrap
            }
        };
    }

    private static string GetLessonGradeLabel(string? gradeLevel)
    {
        var grade = gradeLevel?.Trim() ?? string.Empty;
        while (grade.StartsWith("Grade", StringComparison.OrdinalIgnoreCase))
        {
            grade = grade["Grade".Length..].TrimStart(' ', ':', '-');
        }

        return string.IsNullOrWhiteSpace(grade) ? "Grade not specified" : $"Grade {grade}";
    }

    private static Color GetLessonAccentColor(LessonPlan? plan)
    {
        var identity = $"{plan?.Category} {plan?.Activity}".ToLowerInvariant();
        if (identity.Contains("soccer") || identity.Contains("volleyball") || identity.Contains("water"))
        {
            return Color.FromArgb("#397D8D");
        }

        if (identity.Contains("team") || identity.Contains("partner") || identity.Contains("cooperative"))
        {
            return Color.FromArgb("#C66D52");
        }

        if (identity.Contains("fitness") || identity.Contains("movement") || identity.Contains("sensory"))
        {
            return Color.FromArgb("#B17F13");
        }

        return Color.FromArgb("#2B7650");
    }

    private static string GetLessonIcon(LessonPlan? plan)
    {
        var identity = $"{plan?.Category} {plan?.Activity}".ToLowerInvariant();
        if (identity.Contains("basketball"))
        {
            return "🏀";
        }

        if (identity.Contains("soccer"))
        {
            return "⚽";
        }

        if (identity.Contains("volleyball"))
        {
            return "🏐";
        }

        if (identity.Contains("team") || identity.Contains("partner") || identity.Contains("cooperative"))
        {
            return "🤝";
        }

        if (identity.Contains("movement") || identity.Contains("fitness"))
        {
            return "🏃";
        }

        if (identity.Contains("sensory"))
        {
            return "🌿";
        }

        if (identity.Contains("target") || identity.Contains("throw"))
        {
            return "🎯";
        }

        return "📋";
    }

    private Border CreateCard(CatalogItem item)
    {
        if (_section == "lessons")
        {
            return CreateLessonPlanCard(item);
        }

        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new(74), new(GridLength.Star), new(24) },
            ColumnSpacing = 12,
            Padding = new Thickness(10, 9),
            MinimumHeightRequest = _section == "drills" ? 88 : 76
        };

        if (!string.IsNullOrWhiteSpace(item.Image))
        {
            row.Add(new Image
            {
                Source = item.Image,
                Aspect = Aspect.AspectFit,
                HeightRequest = 64,
                WidthRequest = 68,
                VerticalOptions = LayoutOptions.Center
            }, 0, 0);
        }
        else
        {
            row.Add(new Label
            {
                Text = item.Icon,
                FontSize = 36,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            }, 0, 0);
        }

        var text = new VerticalStackLayout
        {
            Spacing = 3,
            VerticalOptions = LayoutOptions.Center
        };
        text.Children.Add(new Label
        {
            Text = item.Title,
            FontSize = _section == "drills" ? 16 : 17,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#171717")
        });
        text.Children.Add(new Label
        {
            Text = item.Description,
            FontSize = 12,
            TextColor = Color.FromArgb("#526579")
        });
        row.Add(text, 1, 0);
        row.Add(new Label
        {
            Text = "›",
            FontSize = 28,
            TextColor = Color.FromArgb("#526579"),
            VerticalTextAlignment = TextAlignment.Center,
            HorizontalTextAlignment = TextAlignment.Center
        }, 2, 0);

        var card = new Border
        {
            BackgroundColor = _section == "sportCategories" ? Color.FromArgb(item.Color) : Colors.White,
            Stroke = Color.FromArgb("#DCE4EA"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) },
            Content = row
        };
        card.GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(async () => await OpenItemAsync(item))
        });
        return card;
    }

    private View CreateSchoolLevelBanner()
    {
        var level = GetSchoolLevelInfo();
        return new Border
        {
            BackgroundColor = Color.FromArgb(level.Color),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) },
            Padding = new Thickness(14, 12),
            Content = new VerticalStackLayout
            {
                Spacing = 3,
                Children =
                {
                    new Label
                    {
                        Text = $"{level.Name} activities",
                        FontSize = 18,
                        FontAttributes = FontAttributes.Bold,
                        TextColor = Color.FromArgb("#171717")
                    },
                    new Label
                    {
                        Text = level.Description,
                        FontSize = 13,
                        TextColor = Color.FromArgb("#526579")
                    }
                }
            }
        };
    }

    private static void BuildLessonPlanDetail(VerticalStackLayout body, LessonPlan plan)
    {
        var mediaUrl = !string.IsNullOrWhiteSpace(plan.GifUrl) ? plan.GifUrl : plan.ImageUrl;
        if (!string.IsNullOrWhiteSpace(mediaUrl))
        {
            body.Children.Add(new Border
            {
                BackgroundColor = Color.FromArgb("#E2F0E7"),
                Stroke = Color.FromArgb("#D5E3D7"),
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(18) },
                Padding = new Thickness(6),
                Content = new Image
                {
                    Source = mediaUrl,
                    HeightRequest = 250,
                    Aspect = Aspect.AspectFit,
                    IsAnimationPlaying = true
                }
            });
        }

        var overview = new VerticalStackLayout { Spacing = 7 };
        overview.Children.Add(new Label
        {
            Text = "LESSON SNAPSHOT",
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            CharacterSpacing = 1.2,
            TextColor = Color.FromArgb("#456358")
        });
        overview.Children.Add(new Label
        {
            Text = plan.Activity,
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#18352B"),
            LineBreakMode = LineBreakMode.WordWrap
        });
        overview.Children.Add(new Label
        {
            Text = plan.Category,
            FontSize = 15,
            TextColor = Color.FromArgb("#42574A"),
            LineBreakMode = LineBreakMode.WordWrap
        });
        if (plan.Locked)
        {
            overview.Children.Add(CreateLessonChip("Completed", "#FFF1B8", "#5C4A13"));
        }

        var metadata = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new(GridLength.Star), new(GridLength.Star) },
            ColumnSpacing = 8,
            Margin = new Thickness(0, 4, 0, 0)
        };
        metadata.Add(CreateLessonMetadataCell("SCHOOL LEVEL", plan.SchoolLevel, "#DCECF3"), 0, 0);
        metadata.Add(CreateLessonMetadataCell("GRADE", GetLessonGradeLabel(plan.GradeLevel), "#FFF1B8"), 1, 0);
        overview.Children.Add(metadata);
        body.Children.Add(new Border
        {
            BackgroundColor = Color.FromArgb("#E5F0E6"),
            Stroke = Color.FromArgb("#C9DCCB"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(18) },
            Padding = new Thickness(17),
            Content = overview
        });

        var schedule = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = 12,
            Padding = new Thickness(16, 14)
        };
        schedule.Add(new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label
                {
                    Text = "SCHEDULED",
                    FontSize = 11,
                    FontAttributes = FontAttributes.Bold,
                    CharacterSpacing = 1,
                    TextColor = Color.FromArgb("#456358")
                },
                new Label
                {
                    Text = plan.ScheduledDate.ToString("D"),
                    FontSize = 15,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = Color.FromArgb("#18352B"),
                    LineBreakMode = LineBreakMode.WordWrap
                }
            }
        }, 0, 0);
        schedule.Add(new Border
        {
            BackgroundColor = Color.FromArgb("#DCECF3"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            Padding = new Thickness(12, 9),
            VerticalOptions = LayoutOptions.Center,
            Content = new Label
            {
                Text = $"{plan.DurationMinutes} min",
                FontSize = 14,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb("#315D70"),
                HorizontalTextAlignment = TextAlignment.Center
            }
        }, 1, 0);
        body.Children.Add(new Border
        {
            BackgroundColor = Color.FromArgb("#FFFEF7"),
            Stroke = Color.FromArgb("#D5E3D7"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(18) },
            Content = schedule
        });

        var objectives = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label
                {
                    Text = "WHAT YOU’LL PRACTICE",
                    FontSize = 12,
                    FontAttributes = FontAttributes.Bold,
                    CharacterSpacing = 0.8,
                    TextColor = Color.FromArgb("#456358")
                },
                new Label
                {
                    Text = plan.Objectives,
                    FontSize = 16,
                    TextColor = Color.FromArgb("#263A30"),
                    LineBreakMode = LineBreakMode.WordWrap
                }
            }
        };
        body.Children.Add(new Border
        {
            BackgroundColor = Color.FromArgb("#FFFEF7"),
            Stroke = Color.FromArgb("#D5E3D7"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(18) },
            Padding = new Thickness(17),
            Content = objectives
        });
    }

    private static Border CreateLessonMetadataCell(string label, string value, string color)
    {
        return new Border
        {
            BackgroundColor = Color.FromArgb(color),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            Padding = new Thickness(11, 9),
            Content = new VerticalStackLayout
            {
                Spacing = 3,
                Children =
                {
                    new Label
                    {
                        Text = label,
                        FontSize = 10,
                        FontAttributes = FontAttributes.Bold,
                        CharacterSpacing = 0.6,
                        TextColor = Color.FromArgb("#40584B")
                    },
                    new Label
                    {
                        Text = value,
                        FontSize = 14,
                        FontAttributes = FontAttributes.Bold,
                        TextColor = Color.FromArgb("#18352B"),
                        LineBreakMode = LineBreakMode.WordWrap
                    }
                }
            }
        };
    }

    private void BuildDetail(VerticalStackLayout body)
    {
        if (_section == "lessonDetails")
        {
            if (_lessonPlan is not { } plan)
            {
                body.Children.Add(new Border
                {
                    BackgroundColor = Color.FromArgb("#FFFEF7"),
                    Stroke = Color.FromArgb("#D5E3D7"),
                    StrokeThickness = 1,
                    StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(18) },
                    Padding = new Thickness(18),
                    Content = new VerticalStackLayout
                    {
                        Spacing = 6,
                        Children =
                        {
                            new Label
                            {
                                Text = "Lesson plan unavailable",
                                FontSize = 20,
                                FontAttributes = FontAttributes.Bold,
                                TextColor = Color.FromArgb("#18352B")
                            },
                            new Label
                            {
                                Text = "Return to the lesson list and choose a plan to view its details.",
                                FontSize = 15,
                                TextColor = Color.FromArgb("#42574A")
                            }
                        }
                    }
                });
                return;
            }

            BuildLessonPlanDetail(body, plan);
            return;
        }

        if (_section == "drillDetails")
        {
            body.Children.Add(new Border
            {
                HeightRequest = 210,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16) },
                BackgroundColor = Colors.White,
                Content = new Grid
                {
                    Children =
                    {
                        new Image { Source = "modified_basketball.png", Aspect = Aspect.AspectFit, Margin = 16 },
                        new Label
                        {
                            Text = "▶",
                            FontSize = 30,
                            TextColor = Colors.White,
                            BackgroundColor = Color.FromArgb("#99000000"),
                            HorizontalOptions = LayoutOptions.Center,
                            VerticalOptions = LayoutOptions.Center,
                            Padding = new Thickness(18, 10)
                        }
                    }
                }
            });
            AddDetailSection(body, "Description", GetDrillDescription());
            AddSteps(body, "Step-by-Step Instructions", GetDrillSteps());
            return;
        }

        if (_section == nameof(EquipmentDetails))
        {
            if (_equipmentModification is not { } modification)
            {
                return;
            }

            body.Children.Add(new Image
            {
                Source = GetEquipmentImage(modification.ImageUrl),
                IsAnimationPlaying = true,
                HeightRequest = 240,
                Aspect = Aspect.AspectFit,
                BackgroundColor = Colors.White
            });
            if (!string.IsNullOrWhiteSpace(modification.Description))
            {
                AddDetailSection(body, "Description", modification.Description);
            }
            if (modification.Steps.Count > 0)
            {
                AddSteps(body, "Modification Steps", modification.Steps);
            }

            return;
        }

        AddDetailSection(body, "Helpful strategies", $"Use these {_category.ToLowerInvariant()} supports to help students feel comfortable, confident, and included during activities.");
        AddSteps(body, "Try these supports", new[]
        {
            "Ask the student what support feels helpful.",
            "Explain the activity with clear, simple language.",
            "Offer choices and allow extra practice time.",
            "Adjust the activity to match the student's needs."
        });
    }

    private static void AddDetailSection(VerticalStackLayout parent, string title, string description)
    {
        parent.Children.Add(new Label
        {
            Text = title,
            FontSize = 21,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#111111"),
            Margin = new Thickness(0, 4, 0, 0)
        });
        parent.Children.Add(new Label
        {
            Text = description,
            FontSize = 15,
            TextColor = Color.FromArgb("#263238")
        });
    }

    private static void AddSteps(VerticalStackLayout parent, string title, IReadOnlyList<string> steps)
    {
        var content = new VerticalStackLayout { Spacing = 12 };
        content.Children.Add(new Label
        {
            Text = title,
            FontSize = 19,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#111111")
        });

        for (var index = 0; index < steps.Count; index++)
        {
            var step = new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection { new(38), new(GridLength.Star) },
                ColumnSpacing = 10
            };
            var number = new Border
            {
                WidthRequest = 32,
                HeightRequest = 32,
                StrokeThickness = 0,
                StrokeShape = new Ellipse(),
                BackgroundColor = Color.FromArgb("#1464D2"),
                Content = new Label
                {
                    Text = (index + 1).ToString(),
                    FontAttributes = FontAttributes.Bold,
                    TextColor = Colors.White,
                    HorizontalTextAlignment = TextAlignment.Center,
                    VerticalTextAlignment = TextAlignment.Center
                }
            };
            step.Add(number, 0, 0);
            step.Add(new Label
            {
                Text = steps[index],
                FontSize = 14,
                TextColor = Color.FromArgb("#243B53"),
                VerticalTextAlignment = TextAlignment.Center
            }, 1, 0);
            content.Children.Add(step);
        }

        parent.Children.Add(new Border
        {
            BackgroundColor = Color.FromArgb("#E3F0FF"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) },
            Padding = new Thickness(14),
            Content = content
        });
    }

    private async Task OpenItemAsync(CatalogItem item)
    {
        if (item.LessonPlan is { } plan)
        {
            await Shell.Current.GoToAsync(StudentRoutes.Catalog, new ShellNavigationQueryParameters
            {
                ["section"] = "lessonDetails",
                ["lessonPlan"] = plan
            });
            return;
        }

        if (item.ActivityId is int activityId)
        {
            await Shell.Current.GoToAsync(StudentRoutes.EquipmentSelection, new ShellNavigationQueryParameters
            {
                ["category"] = item.Title,
                ["activityId"] = activityId
            });
            return;
        }

        if (item.Modification is { } modification)
        {
            await Shell.Current.GoToAsync(StudentRoutes.EquipmentDetails, new ShellNavigationQueryParameters
            {
                ["modification"] = modification
            });
            return;
        }

        var section = _section switch
        {
            "activities" => "sportCategories",
            "sportCategories" => "drills",
            "drills" => "drillDetails",
            "support" => "supportDetail",
            _ => "activities"
        };
        var category = _section is "activities" or "sportCategories" or "lessons" or "support"
            ? item.Title
            : _category;
        var selectedItem = _section is "drills" or "support" or "lessons" ? item.Title : string.Empty;
        var parameters = $"section={Uri.EscapeDataString(section)}&category={Uri.EscapeDataString(category)}";
        if (!string.IsNullOrWhiteSpace(selectedItem))
        {
            parameters += $"&item={Uri.EscapeDataString(selectedItem)}";
        }

        await Shell.Current.GoToAsync($"{StudentRoutes.Catalog}?{parameters}");
    }

    private IReadOnlyList<CatalogItem> GetItems()
    {
        if (_section == "activities")
        {
            return GetActivitiesForSchoolLevel();
        }

        return _section switch
        {
            "activities" =>
            [
                new("Basketball", "Modifications · Videos", "🏀", "#E3F0FF"),
                new("Soccer", "Modifications · Videos", "⚽", "#E8F5E9"),
                new("Track & Field", "Modifications · Videos", "👟", "#FFF3E0"),
                new("Throwing & Catching", "Modifications · Videos", "🔴", "#F3E5F5"),
                new("Cooperative Games", "Modifications · Videos", "👥", "#E0F7FA"),
                new("Fitness Activities", "Modifications · Videos", "🏋️", "#FFF8E1")
            ],
            "sportCategories" =>
            [
                new("Shooting Drills", "Practice shooting with adapted equipment", "🏀", "#E3F0FF"),
                new("Dribbling Drills", "Build ball control and confidence", "🏀", "#E8F5E9"),
                new("Passing Drills", "Partner and team passing activities", "🤝", "#FFF3E0"),
                new("Game Play Modifications", "Inclusive ways to play together", "👥", "#F3E5F5"),
                new("Equipment & Setup", "Choose equipment and set up the space", "🎒", "#E0F7FA"),
                new("Lesson Ideas", "Adapted basketball lesson activities", "📋", "#FFF8E1")
            ],
            "drills" => GetDrills(),
            "equipment" or nameof(EquipmentModificationSelectionPage) => _equipmentItems,
            "lessons" => _lessonPlans
                .Where(plan => !_lockedLessonPlansOnly || plan.Locked)
                .Select(plan => new CatalogItem(
                plan.Title,
                $"{plan.SchoolLevel} · {GetLessonGradeLabel(plan.GradeLevel)} · {plan.Activity}",
                "☷",
                "#E3F0FF",
                !string.IsNullOrWhiteSpace(plan.GifUrl) ? plan.GifUrl : plan.ImageUrl ?? string.Empty,
                LessonPlan: plan)).ToArray(),
            "support" =>
            [
                new("Sensory Support", "Create a comfortable activity space", "👂", "#FCE0E0"),
                new("Physical Support", "Adapt movement and equipment", "♿", "#DFEDFF"),
                new("Cognitive Support", "Make directions easier to follow", "🧠", "#DDF4E4"),
                new("Behavior Support", "Encourage positive participation", "👥", "#FFF2C6"),
                new("Communication Support", "Support communication and choice", "♡", "#E7DEFF")
            ],
            _ => []
        };
    }

    private IReadOnlyList<CatalogItem> GetActivitiesForSchoolLevel() => GetSchoolLevelInfo().Name switch
    {
        "Elementary School" =>
        [
            new("Animal Movement", "Move, balance, and pretend through a story", "Animal", "#E3F0FF"),
            new("Color Cone Adventure", "Follow visual cues through an obstacle course", "Cones", "#E8F5E9"),
            new("Balloon Volleyball", "Keep the balloon moving with a partner", "Balloon", "#FFF3E0"),
            new("Throwing Targets", "Practice aiming with soft, easy-grip objects", "Target", "#F3E5F5"),
            new("Freeze Dance", "Build body awareness with music and movement", "Music", "#E0F7FA"),
            new("Team Treasure Hunt", "Work together to find and carry objects", "Map", "#FFF8E1")
        ],
        "Middle School" =>
        [
            new("Partner Passing", "Build control, timing, and communication", "Partners", "#E3F0FF"),
            new("Modified Basketball", "Practice dribbling and shooting with options", "Basketball", "#E8F5E9"),
            new("Target Soccer", "Aim and pass using accessible targets", "Soccer", "#FFF3E0"),
            new("Fitness Circuit", "Rotate through strength, balance, and cardio stations", "Fitness", "#F3E5F5"),
            new("Cooperative Challenges", "Solve movement challenges as a team", "Team", "#E0F7FA"),
            new("Track & Field Skills", "Explore running, jumping, and throwing", "Track", "#FFF8E1")
        ],
        _ =>
        [
            new("Goalball", "Use sound, strategy, and teamwork to score", "Sound", "#E3F0FF"),
            new("Inclusive Team Sports", "Choose roles and rules that support participation", "Team", "#E8F5E9"),
            new("Strength & Conditioning", "Build a personal fitness routine safely", "Strength", "#FFF3E0"),
            new("Adapted Volleyball", "Use modified serves, boundaries, and equipment", "Volleyball", "#F3E5F5"),
            new("Walking & Wellness", "Set movement goals and track progress", "Walking", "#E0F7FA"),
            new("Leadership Games", "Practice communication, choice, and peer support", "Leadership", "#FFF8E1")
        ]
    };

    private static string NormalizeLessonSchoolLevel(string? schoolLevel)
    {
        var level = schoolLevel?.Trim() ?? string.Empty;
        return string.Equals(level, "Elementary School", StringComparison.OrdinalIgnoreCase)
            ? "Elementary"
            : level;
    }

    private static (string Name, string Description, string Color) GetSchoolLevelInfo()
    {
        var schoolLevel = Preferences.Get(StudentHomePage.SchoolLevelPreferenceKey, "Elementary School");
        return schoolLevel switch
        {
            "Middle School" => ("Middle School", "Build skills, confidence, and teamwork with flexible challenges.", "#B9DDFB"),
            "High School" => ("High School", "Explore independence, wellness, and meaningful participation.", "#BFE8D0"),
            _ => ("Elementary School", "Learn through play, exploration, and positive movement experiences.", "#FFE29B")
        };
    }

    private IReadOnlyList<CatalogItem> GetDrills()
    {
        var drills = _category.Contains("Dribbling", StringComparison.OrdinalIgnoreCase)
            ? new[] { "Stationary Dribble", "Seated Ball Control", "Cone Dribble", "Partner Dribble", "Modified Game Dribble" }
            : _category.Contains("Passing", StringComparison.OrdinalIgnoreCase)
                ? new[] { "Partner Chest Pass", "Seated Passing", "Target Pass", "Rolling Pass", "Team Circle Pass" }
                : new[] { "Stationary Shot", "Close Range Shot", "Modified Hoop Shot", "Seated Shot", "Partner Assist Shot" };
        return drills.Select(title => new CatalogItem(title, "● Video     △ Steps", string.Empty, "#FFFFFF", "modified_basketball.png")).ToArray();
    }

    private string GetPageTitle() => _section switch
    {
        "activities" => "Activities",
        "sportCategories" => string.IsNullOrWhiteSpace(_category) ? "Activities" : _category,
        "drills" => string.IsNullOrWhiteSpace(_category) ? "Drills" : _category,
        "drillDetails" => string.IsNullOrWhiteSpace(_item) ? "Drill Details" : _item,
        "equipment" => "Equipment Modifications",
        nameof(EquipmentModificationSelectionPage) => _category,
        nameof(EquipmentDetails) => _equipmentModification?.Name ?? "Equipment Modification",
        "lessons" => "Lesson Plans",
        "lessonDetails" => _lessonPlan?.Title ?? "Lesson Plan Details",
        "support" => "Student Support Strategies",
        "supportDetail" => string.IsNullOrWhiteSpace(_item) ? "Support Strategies" : _item,
        _ => "Adapted PE"
    };

    private string GetSectionSubtitle() => _section switch
    {
        "activities" => $"Activities selected for {GetSchoolLevelInfo().Name.ToLowerInvariant()} learners.",
        "sportCategories" => "Choose a skill or activity.",
        "drills" => "Adapted drills with videos and step-by-step instructions.",
        "equipment" => "Find equipment modifications for every activity.",
        nameof(EquipmentModificationSelectionPage) => "Choose an equipment modification.",
        "lessons" => "Browse lesson plans from the database. Select a plan to view its details.",
        "support" => "Choose a strategy to support every student.",
        _ => string.Empty
    };

    private string GetSearchPlaceholder() => _section switch
    {
        "activities" => "Search activities...",
        "drills" => "Search drills...",
        "equipment" => "Search activity to modify...",
        nameof(EquipmentModificationSelectionPage) => "Search modifications...",
        "lessons" => "Search lesson plans...",
        "support" => "Search strategies...",
        _ => $"Search {_category.ToLowerInvariant()}..."
    };

    private string GetDrillDescription() => $"A {_item.ToLowerInvariant()} drill to help students practice basketball skills, build confidence, and participate at a comfortable pace.";

    private static string[] GetDrillSteps() =>
    [
        "Position the student at a comfortable distance from the hoop.",
        "Use a modified ball or equipment if needed.",
        "Encourage proper hand placement and controlled movement.",
        "Allow multiple practice attempts and celebrate progress."
    ];

    private static string GetEquipmentImage(string? imageUrl) =>
        string.IsNullOrWhiteSpace(imageUrl) ? "other_equipment.png" : imageUrl;

    private sealed record CatalogItem(
        string Title, string Description, string Icon, string Color, string Image = "",
        int? ActivityId = null, EquipmentModification? Modification = null, LessonPlan? LessonPlan = null);
}

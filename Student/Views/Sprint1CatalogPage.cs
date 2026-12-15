using System.Diagnostics;
using APEStudentAI.BusinessLogic;
using APEStudentAI.BusinessLogic.Models;
using IDatabase = Client_App.Models.IDatabase;
using LessonPlan = Client_App.Models.LessonPlan;
using Microsoft.Maui.Controls.Shapes;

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
        BackgroundColor = Color.FromArgb("#F5F7FA");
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
            Padding = new Thickness(18, 12, 18, 22),
            Spacing = 14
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
                FontSize = 15,
                TextColor = Color.FromArgb("#667085"),
                HorizontalTextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 4)
            });

            var searchBar = new SearchBar
            {
                Placeholder = GetSearchPlaceholder(),
                IsEnabled = !IsEquipmentList || _hasLoadedEquipment,
                BackgroundColor = Colors.White,
                TextColor = Color.FromArgb("#243B53"),
                PlaceholderColor = Color.FromArgb("#7B8794"),
                Margin = new Thickness(0, 0, 0, 2)
            };
            body.Children.Add(searchBar);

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
        body.Children.Add(new Label
        {
            Text = _lessonPlansLoadFailed ? "Couldn’t load lesson plans."
                : _isLoadingLessonPlans ? "Loading lesson plans…"
                : _lockedLessonPlansOnly
                    ? "No completed lesson plans are available for this school level."
                    : "No lesson plans are available.",
            TextColor = Color.FromArgb("#667085"),
            HorizontalTextAlignment = TextAlignment.Center
        });

        if (_lessonPlansLoadFailed)
        {
            var retryButton = new Button { Text = "Try again", HorizontalOptions = LayoutOptions.Center };
            retryButton.Clicked += async (_, _) => await LoadLessonPlansAsync();
            body.Children.Add(retryButton);
        }
    }

    private View CreateHeader()
    {
        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new(54), new(GridLength.Star), new(54) },
            Padding = new Thickness(10, 8),
            BackgroundColor = Colors.White
        };
        var backButton = new Button
        {
            Text = "‹",
            FontSize = 38,
            TextColor = Color.FromArgb("#243B53"),
            BackgroundColor = Colors.Transparent,
            Padding = new Thickness(4, 0),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center
        };
        backButton.Clicked += async (_, _) => await Shell.Current.GoToAsync("..");
        header.Add(backButton, 0, 0);
        header.Add(new Label
        {
            Text = GetPageTitle(),
            FontSize = 19,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#111111"),
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation
        }, 1, 0);
        return header;
    }

    private Border CreateCard(CatalogItem item)
    {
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

    private void BuildDetail(VerticalStackLayout body)
    {
        if (_section == "lessonDetails")
        {
            if (_lessonPlan is not { } plan)
            {
                AddDetailSection(body, "Lesson plan unavailable", "Return to the lesson list and choose a plan to view its details.");
                return;
            }

            var mediaUrl = !string.IsNullOrWhiteSpace(plan.GifUrl) ? plan.GifUrl : plan.ImageUrl;
            if (!string.IsNullOrWhiteSpace(mediaUrl))
            {
                body.Children.Add(new Image
                {
                    Source = mediaUrl,
                    HeightRequest = 240,
                    Aspect = Aspect.AspectFit,
                    BackgroundColor = Colors.White
                });
            }

            AddDetailSection(body, "Overview", $"{plan.SchoolLevel} · Grade {plan.GradeLevel}\n{plan.Category} · {plan.Activity}");
            AddDetailSection(body, "Scheduled", $"{plan.ScheduledDate.ToString("D")} · {plan.DurationMinutes} minutes");
            AddDetailSection(body, "Objectives", plan.Objectives);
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
                $"{plan.SchoolLevel} · Grade {plan.GradeLevel} · {plan.Activity}",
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

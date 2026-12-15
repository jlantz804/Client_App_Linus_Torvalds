using Microsoft.Maui.Controls.Shapes;

namespace APEStudentAI.App;

public sealed class StudentHomePage : ContentPage
{
    public const string SchoolLevelPreferenceKey = "SchoolLevel";

    public static Task SetSchoolLevelAndNavigateAsync(string schoolLevel)
    {
        Preferences.Set(SchoolLevelPreferenceKey, schoolLevel);
        return Shell.Current.GoToAsync(StudentRoutes.Home);
    }

    public StudentHomePage()
    {
        Title = "Adapted PE";
        BackgroundColor = Colors.White;
        Shell.SetNavBarIsVisible(this, false);

        var schoolLevel = Preferences.Get(SchoolLevelPreferenceKey, "Elementary School");
        var menu = new VerticalStackLayout
        {
            Padding = new Thickness(20, 30, 20, 20),
            Spacing = 12
        };

        menu.Children.Add(new Label
        {
            Text = "Adapted PE",
            FontSize = 30,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#111111"),
            HorizontalTextAlignment = TextAlignment.Center
        });
        menu.Children.Add(new Label
        {
            Text = $"{schoolLevel}  ·  Support. Modify. Include.",
            FontSize = 15,
            TextColor = Color.FromArgb("#667085"),
            HorizontalTextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 8)
        });

        if (StudentModeSession.IsTeacherPreview)
        {
            menu.Children.Add(new Label
            {
                Text = "TEACHER PREVIEW · STUDENT READ-ONLY VIEW",
                TextColor = Color.FromArgb("#216A50"),
                FontAttributes = FontAttributes.Bold,
                HorizontalTextAlignment = TextAlignment.Center
            });

            var exitButton = new Button
            {
                Text = "← Back to Teacher Workspace",
                BackgroundColor = Color.FromArgb("#216A50"),
                TextColor = Colors.White,
                CornerRadius = 12
            };
            exitButton.Clicked += async (_, _) =>
            {
                StudentModeSession.IsTeacherPreview = false;
                await Shell.Current.GoToAsync("..");
            };
            menu.Children.Add(exitButton);
        }
        else
        {
            var changeSchoolButton = new Button
            {
                Text = "Change School Level",
                BackgroundColor = Color.FromArgb("#EDF3F8"),
                TextColor = Color.FromArgb("#1464D2")
            };
            changeSchoolButton.Clicked += async (_, _) =>
                await Shell.Current.GoToAsync($"//StudentSection/{StudentRoutes.Selection}");
            menu.Children.Add(changeSchoolButton);
        }

        menu.Children.Add(CreateMenuCard("🏃", "Activities", "Find inclusive sports, drills, and games.", "#B9DDFB", "activities"));
        menu.Children.Add(CreateMenuCard("🏀", "Equipment Modifications", "Explore equipment that makes movement easier.", "#BFE8D0", "equipment"));
        menu.Children.Add(CreateMenuCard("☷", "Lesson Plans", "Browse adapted lesson ideas.", "#FFE29B", "lessons"));
        menu.Children.Add(CreateMenuCard("👥", "Student Support Strategies", "Find sensory, physical, and learning supports.", "#D8C2F5", "support"));
        var activityLibraryButton = new Button
        {
            Text = "Open activity library",
            TextColor = Color.FromArgb("#1464D2"),
            BackgroundColor = Colors.White,
            BorderColor = Color.FromArgb("#DCE4EA"),
            BorderWidth = 1
        };
        activityLibraryButton.Clicked += async (_, _) => await Shell.Current.GoToAsync(StudentRoutes.Activities);
        menu.Children.Add(activityLibraryButton);

        var content = new Grid { RowDefinitions = new RowDefinitionCollection { new(GridLength.Star), new(72) } };
        content.Add(new ScrollView { Content = menu }, 0, 0);
        content.Add(CreateBottomNavigation(
            StudentModeSession.IsTeacherPreview ? ".." : $"//StudentSection/{StudentRoutes.Selection}"), 0, 1);
        Content = content;
    }

    private static Border CreateMenuCard(string icon, string title, string description, string color, string section)
    {
        var cardContent = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new(64),
                new(GridLength.Star),
                new(24)
            },
            ColumnSpacing = 10,
            Padding = new Thickness(14, 13)
        };
        cardContent.Add(new Label
        {
            Text = icon,
            FontSize = 34,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        }, 0, 0);

        var text = new VerticalStackLayout
        {
            Spacing = 3,
            VerticalOptions = LayoutOptions.Center
        };
        text.Children.Add(new Label
        {
            Text = title,
            FontSize = 17,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#171717")
        });
        text.Children.Add(new Label
        {
            Text = description,
            FontSize = 13,
            TextColor = Color.FromArgb("#526579")
        });
        cardContent.Add(text, 1, 0);
        cardContent.Add(new Label
        {
            Text = "›",
            FontSize = 30,
            TextColor = Color.FromArgb("#222222"),
            VerticalTextAlignment = TextAlignment.Center,
            HorizontalTextAlignment = TextAlignment.Center
        }, 2, 0);

        var card = new Border
        {
            BackgroundColor = Color.FromArgb(color),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16) },
            Content = cardContent,
            MinimumHeightRequest = 88
        };
        card.GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(async () => await OpenSectionAsync(section))
        });
        return card;
    }

    internal static Grid CreateBottomNavigation(string homeRoute = "..", bool showSections = true)
    {
        var navigation = new Grid
        {
            Padding = new Thickness(4, 6),
            BackgroundColor = Colors.White
        };
        if (!showSections)
        {
            navigation.Padding = new Thickness(4, 6, 4, 0);
        }

        AddNavigationItem(navigation, 0, "⌂", "Home", () => Shell.Current.GoToAsync(homeRoute), tapWholeBar: !showSections);
        if (showSections)
        {
            navigation.ColumnDefinitions = new ColumnDefinitionCollection
            {
                new(GridLength.Star), new(GridLength.Star)
            };
            AddNavigationItem(navigation, 1, "⌕", "Search", async () => await OpenSectionAsync("activities"));
        }
        return navigation;
    }

    private static void AddNavigationItem(Grid grid, int column, string icon, string label, Func<Task> action, bool tapWholeBar = false)
    {
        var item = new VerticalStackLayout
        {
            Spacing = 0,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };
        if (tapWholeBar)
        {
            item.VerticalOptions = LayoutOptions.End;
        }
        item.Children.Add(new Label
        {
            Text = icon,
            FontSize = 25,
            TextColor = column == 0 ? Color.FromArgb("#1464D2") : Color.FromArgb("#52606D"),
            HorizontalTextAlignment = TextAlignment.Center
        });
        item.Children.Add(new Label
        {
            Text = label,
            FontSize = 11,
            TextColor = column == 0 ? Color.FromArgb("#1464D2") : Color.FromArgb("#52606D"),
            HorizontalTextAlignment = TextAlignment.Center
        });
        View tapTarget = tapWholeBar ? grid : item;
        tapTarget.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(async () => await action()) });
        grid.Add(item, column, 0);
    }

    private static async Task OpenSectionAsync(string section)
    {
        // NEW: Open the live classroom join screen, not the old prototype catalog.
        if (section == "lessons")
        {
            await Shell.Current.GoToAsync(StudentRoutes.JoinLesson);
            return;
        }

        if (section == "activities")
        {
            await Shell.Current.GoToAsync(StudentRoutes.Activities);
            return;
        }

        if (section == "equipment")
        {
            await Shell.Current.GoToAsync(StudentRoutes.Equipment);
            return;
        }

        await Shell.Current.GoToAsync($"{StudentRoutes.Catalog}?section={section}");
    }
}

using Microsoft.Extensions.Logging;

namespace Client_App;

using Client_App.Models;

public static class MauiProgram
{

    public static SupabaseService Supabase { get; } = new();
    public static BusinessLogic BusinessLogic { get; } = new(new Database(Supabase));

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton(MauiProgram.Supabase);
        // NEW: Shared lesson session service and teacher/student pages.
        builder.Services.AddSingleton<LessonSessionService>();
        builder.Services.AddTransient<LessonRosterPage>();
        builder.Services.AddTransient<APEStudentAI.App.Views.JoinLessonPage>();
        builder.Services.AddSingleton<IDatabase, Database>();

        // Rishi: Activities now use BusinessLogic -> IDatabase -> Database.
        builder.Services.AddSingleton<BusinessLogic>(MauiProgram.BusinessLogic);
        builder.Services.AddTransient<ActivitiesPage>();
        builder.Services.AddTransient<EquipmentModificationsPage>();
        builder.Services.AddTransient<DrillsPage>();

        // Student app services. Separate Supabase client: students use a read-only UI.
        builder.Services.AddSingleton<APEStudentAI.Database.IActivityRepository>(_ =>
            new APEStudentAI.Database.SupabaseActivityRepository(
                SupabaseSettings.ProjectUrl, SupabaseSettings.PublishableKey));
        builder.Services.AddSingleton<APEStudentAI.BusinessLogic.IActivityService,
            APEStudentAI.BusinessLogic.ActivityService>();
        builder.Services.AddTransient<APEStudentAI.App.ViewModels.ActivitiesViewModel>();
        builder.Services.AddTransient<APEStudentAI.App.ViewModels.ActivityDetailViewModel>();
        builder.Services.AddTransient<APEStudentAI.App.StudentHomePage>();
        builder.Services.AddTransient<APEStudentAI.App.Views.SchoolSelectionPage>();
        builder.Services.AddTransient<APEStudentAI.App.Views.Sprint1CatalogPage>();
        builder.Services.AddTransient<APEStudentAI.App.Views.ActivitiesPage>();
        builder.Services.AddTransient<APEStudentAI.App.Views.ActivityDetailPage>();
        builder.Services.AddTransient<APEStudentAI.App.Views.DrillCategoriesPage>();
        builder.Services.AddTransient<APEStudentAI.App.Views.DrillsPage>();
        builder.Services.AddTransient<APEStudentAI.App.Views.DrillDetailsPage>();
        builder.Services.AddTransient<APEStudentAI.App.Views.EquipmentModifications>();
        builder.Services.AddTransient<APEStudentAI.App.Views.EquipmentModificationSelectionPage>();
        builder.Services.AddTransient<APEStudentAI.App.Views.EquipmentDetails>();


#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}


using AdaptedPE;

namespace Client_App;

public partial class AppShell : Shell
{
    public AppShell(SupabaseService supabase)
    {
        InitializeComponent();
        TeacherSignInShellContent.ContentTemplate = new DataTemplate(() => new TeacherSignInPage(supabase));
        SchoolSelectionShellContent.ContentTemplate = new DataTemplate(() => new SchoolLevelPage(supabase));
        Routing.RegisterRoute(nameof(DestinationPage), typeof(DestinationPage));
        Routing.RegisterRoute(nameof(LessonPlans), typeof(LessonPlans));
        Routing.RegisterRoute(nameof(ActivitiesPage), typeof(ActivitiesPage));
        Routing.RegisterRoute(nameof(EquipmentActivitiesPage), typeof(EquipmentActivitiesPage));
        Routing.RegisterRoute(nameof(EquipmentModificationsPage), typeof(EquipmentModificationsPage));
        Routing.RegisterRoute(nameof(DrillsPage), typeof(DrillsPage));
        Routing.RegisterRoute(nameof(PrivacyPolicyPage), typeof(PrivacyPolicyPage));

        // New student routes are unique and do not conflict with teacher pages.
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.Home, typeof(APEStudentAI.App.StudentHomePage));
        // NEW: Classroom lesson navigation.
        Routing.RegisterRoute(nameof(LessonRosterPage), typeof(LessonRosterPage));
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.JoinLesson, typeof(APEStudentAI.App.Views.JoinLessonPage));
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.Catalog, typeof(APEStudentAI.App.Views.Sprint1CatalogPage));
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.Activities, typeof(APEStudentAI.App.Views.ActivitiesPage));
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.ActivityDetail, typeof(APEStudentAI.App.Views.ActivityDetailPage));
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.DrillCategories, typeof(APEStudentAI.App.Views.DrillCategoriesPage));
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.Drills, typeof(APEStudentAI.App.Views.DrillsPage));
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.DrillDetails, typeof(APEStudentAI.App.Views.DrillDetailsPage));
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.Equipment, typeof(APEStudentAI.App.Views.EquipmentModifications));
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.EquipmentSelection, typeof(APEStudentAI.App.Views.EquipmentModificationSelectionPage));
        Routing.RegisterRoute(APEStudentAI.App.StudentRoutes.EquipmentDetails, typeof(APEStudentAI.App.Views.EquipmentDetails));
    }
}

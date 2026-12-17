using System;

namespace Client_App;

public sealed class PrivacyPolicyPage : ContentPage
{
    public PrivacyPolicyPage()
    {
        Title = "Privacy Policy";
        BackgroundColor = Colors.White;
        Shell.SetNavBarIsVisible(this, true);

        var layout = new VerticalStackLayout
        {
            Padding = new Thickness(24, 20, 24, 40),
            Spacing = 12
        };

        layout.Children.Add(new Label
        {
            Text = "Adapted PE",
            FontSize = 30,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#111111")
        });

        layout.Children.Add(new Label
        {
            Text = "Last updated December 16, 2026",
            FontSize = 14,
            TextColor = Color.FromArgb("#667085")
        });

        AddSection(layout, "Information We Collect",
            "Teachers provide their name, email address and password " +
            "when creating an account. We also collect lesson plans, " +
            "activities, uploaded images and other educational content. " +
            "Students may provide a nickname and classroom code. " +
            "We automatically generate user identifiers and record " +
            "lesson participation and join times.");

        AddSection(layout, "How We Use Information",
            "We use this information to manage accounts, provide " +
            "educational activities, organize lessons and display " +
            "classroom participation and progress. Teachers can view " +
            "student nicknames and participation in their lessons. " +
            "School preferences and recent lesson information may " +
            "also be stored on your device.");

        AddSection(layout, "Data Storage and Sharing",
            "We use Supabase for authentication, database storage " +
            "and uploaded media. Supabase may process technical " +
            "information such as IP addresses for security. " +
            "Lesson content and teacher names may be visible to " +
            "other users. Uploaded media may be accessible to anyone " +
            "with its link. We require service providers to offer " +
            "equivalent privacy protections. We do not sell personal " +
            "information or use it for advertising.");

        AddSection(layout, "Device Permissions",
            "Teachers may choose to use their camera or photo library " +
            "to attach images to lessons. These permissions are " +
            "optional and can be revoked in device settings.");

        AddSection(layout, "Children's Privacy",
            "Students can use educational features without providing " +
            "an email address or full name. Students should use a " +
            "nickname when joining lessons. Parents or guardians " +
            "may contact us regarding their child's information.");

        AddSection(layout, "Data Retention and Deletion",
            "We retain information only as long as necessary to " +
            "provide our educational services or meet legal obligations. " +
            "You may withdraw consent or request deletion of your " +
            "personal information by contacting us. Deleted information " +
            "may remain temporarily in backup systems.");

        AddSection(layout, "Contact Us",
            "For privacy questions or data deletion requests, " +
            "please contact us at kleinhansk@uwosh.edu.");

        Content = new ScrollView
        {
            Content = layout
        };
    }

    private static void AddSection(
        VerticalStackLayout layout,
        string heading,
        string description)
    {
        layout.Children.Add(new Label
        {
            Text = heading,
            FontSize = 19,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#18352B"),
            Margin = new Thickness(0, 10, 0, 0)
        });

        layout.Children.Add(new Label
        {
            Text = description,
            FontSize = 16,
            TextColor = Color.FromArgb("#344054"),
            LineHeight = 1.3
        });
    }
}

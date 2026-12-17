using Client_App;

namespace AdaptedPE;

/*
Author: Joey Lantz
Date: October 4th
Description: This is the school level page logic
Bugs: None found
*/

public partial class SchoolLevelPage : ContentPage
{
    private readonly SupabaseService _supabase;

    public SchoolLevelPage(SupabaseService supabase)
    {
        InitializeComponent();
        _supabase = supabase;
    }

    private void OnDeleteAccountClicked(object? sender, EventArgs e)
    {
        DeleteAccountConfirmationEntry.Text = string.Empty;
        DeleteAccountMessageLabel.IsVisible = false;
        DeleteAccountOverlay.IsVisible = true;
    }

    private void OnCancelDeleteAccountClicked(object? sender, EventArgs e)
    {
        DeleteAccountOverlay.IsVisible = false;
    }

    private async void OnConfirmDeleteAccountClicked(object? sender, EventArgs e)
    {
        DeleteAccountMessageLabel.IsVisible = false;
        if (!string.Equals(DeleteAccountConfirmationEntry.Text, "DELETE", StringComparison.Ordinal))
        {
            DeleteAccountMessageLabel.Text = "Type DELETE exactly to confirm data deletion.";
            DeleteAccountMessageLabel.IsVisible = true;
            return;
        }

        DeleteAccountSubmitButton.IsEnabled = false;
        try
        {
            await _supabase.DeleteAccountDataAsync();
            DeleteAccountOverlay.IsVisible = false;
            await Shell.Current.GoToAsync($"//{nameof(TeacherSignInPage)}");
        }
        catch (Exception)
        {
            DeleteAccountMessageLabel.Text = "We couldn't delete your app data. Please try again.";
            DeleteAccountMessageLabel.IsVisible = true;
        }
        finally
        {
            DeleteAccountSubmitButton.IsEnabled = true;
        }
    }
    private async void OnPrivacyClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(PrivacyPolicyPage));
    }
    private async void OnSignOutClicked(object? sender, EventArgs e)
    {
        var signOutButton = sender as Button;
        if (signOutButton is not null)
        {
            signOutButton.IsEnabled = false;
        }

        try
        {
            await _supabase.SignOutAsync();
            await Shell.Current.GoToAsync($"//{nameof(TeacherSignInPage)}");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Sign out failed", exception.Message, "OK");
        }
        finally
        {
            if (signOutButton is not null)
            {
                signOutButton.IsEnabled = true;
            }
        }
    }

    private async void OnElementarySelected(object? sender, TappedEventArgs e) => await NavigateToDestinationsAsync("Elementary");

    private async void OnMiddleSchoolSelected(object? sender, TappedEventArgs e) => await NavigateToDestinationsAsync("Middle School");

    private async void OnHighSchoolSelected(object? sender, TappedEventArgs e) => await NavigateToDestinationsAsync("High School");

    private Task NavigateToDestinationsAsync(string schoolLevel) =>
        Shell.Current.GoToAsync($"{nameof(DestinationPage)}?schoolLevel={Uri.EscapeDataString(schoolLevel)}");

}

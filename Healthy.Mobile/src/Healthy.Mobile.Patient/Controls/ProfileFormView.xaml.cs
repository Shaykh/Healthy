namespace Healthy.Mobile.Patient.Controls;

/// <summary>Formulaire du profil (identité, adresse, commune, contact d'urgence, couverture déclarative).</summary>
public partial class ProfileFormView : ContentView
{
    public ProfileFormView()
    {
        InitializeComponent();
        BirthDatePicker.MaximumDate = DateTime.Today;
    }
}

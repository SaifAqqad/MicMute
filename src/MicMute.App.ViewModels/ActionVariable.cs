namespace MicMute.App.ViewModels;

/// <summary>A placeholder actions can use, shown in the Actions tab's help.</summary>
/// <param name="Name">The placeholder replaced in arguments and scripts.</param>
/// <param name="EnvironmentName">The environment variable scripts get with the same value.</param>
/// <param name="Meaning">What the value is.</param>
public sealed record ActionVariable(string Name, string EnvironmentName, string Meaning);
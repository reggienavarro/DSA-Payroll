namespace PAYROLL;

internal static class PasswordPolicy
{
    public const string Hint =
        "At least 12 characters with uppercase, lowercase, and a special character";

    public const string ValidationMessage =
        "Password must be at least 12 characters and include at least one uppercase letter, " +
        "one lowercase letter, and one special character.";

    public static bool IsValid(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 12)
            return false;

        bool hasUppercase = false;
        bool hasLowercase = false;
        bool hasSpecial = false;
        foreach (char character in password)
        {
            if (character >= 'A' && character <= 'Z') hasUppercase = true;
            else if (character >= 'a' && character <= 'z') hasLowercase = true;
            else if (!char.IsLetterOrDigit(character) && !char.IsWhiteSpace(character)) hasSpecial = true;
        }

        return hasUppercase && hasLowercase && hasSpecial;
    }
}

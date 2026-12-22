public sealed class RegistrationFailedException : Exception
{
    public IReadOnlyList<string> Errors { get; }

    public RegistrationFailedException(IEnumerable<string> errors)
        : base("User registration failed.")
    {
        Errors = errors.ToList().AsReadOnly();
    }
}
namespace StrideKit.Application.Exceptions
{
    public sealed class LoginFailedException : Exception
    {
        public LoginFailedException()
            : base("Invalid username or password.")
        {
        }
    }
}

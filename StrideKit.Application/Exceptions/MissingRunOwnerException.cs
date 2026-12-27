namespace StrideKit.Application.Exceptions
{
    public sealed class MissingRunOwnerException : Exception
    {
        public MissingRunOwnerException() : base("An authenticated run owner is required.") { }
    }
}

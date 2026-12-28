namespace StrideKit.Domain.Exceptions
{
    public sealed class ShoeHistoryConflictException : InvalidOperationException
    {
        public ShoeHistoryConflictException()
            : base("The run must start at or before the shoe's archive time.")
        {
        }
    }
}

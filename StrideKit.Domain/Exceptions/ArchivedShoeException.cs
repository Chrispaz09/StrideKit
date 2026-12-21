namespace StrideKit.Domain.Exceptions
{
    public sealed class ArchivedShoeException : InvalidOperationException
    {
        public ArchivedShoeException()
            : base("An archived shoe must be restored before it can be modified.")
        {
        }
    }
}

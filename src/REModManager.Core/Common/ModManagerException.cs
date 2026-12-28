namespace REModManager.Core.Common;

/// <summary>An expected failure whose message is written for the user.</summary>
public sealed class ModManagerException : Exception
{
    public ModManagerException(string message) : base(message)
    {
    }

    public ModManagerException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

namespace Corruption.Core;

/// Contact in words, as the local player reads it.
public static class ContactText
{
    /// Like "You're in Bob's ass" or "Bob is in your mouth".
    public static string Describe(Contact contact, string? partner)
    {
        var name = string.IsNullOrEmpty(partner) ? null : partner.Split(' ')[0];
        var part = Zh.Part(contact.Opening);
        return contact.Entering ? $"你正在插入{name ?? "对方"}的{part}" : $"{name ?? "伴侣"}正在插入你的{part}";
    }
}

using System.Runtime.InteropServices;
using System.Text;

sealed class MacKeychainStore(string account) : ISecretStore
{
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const string Foundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private static readonly nint SecurityLibrary = NativeLibrary.Load(Security);
    private static readonly nint FoundationLibrary = NativeLibrary.Load(Foundation);
    private const int NotFound = -25300;

    public string? Read()
    {
        using var query = Query();
        query.Set("kSecReturnData", Marshal.ReadIntPtr(NativeLibrary.GetExport(FoundationLibrary, "kCFBooleanTrue")));
        query.Set("kSecMatchLimit", Constant("kSecMatchLimitOne"));
        var status = SecItemCopyMatching(query.Handle, out var result);
        if (status == NotFound) return null;
        Check(status);
        try
        {
            var bytes = new byte[checked((int)CFDataGetLength(result))];
            Marshal.Copy(CFDataGetBytePtr(result), bytes, 0, bytes.Length);
            return Encoding.UTF8.GetString(bytes);
        }
        finally { CFRelease(result); }
    }

    public void Write(string value)
    {
        using var query = Query();
        using var attributes = new Dictionary();
        attributes.Data("kSecValueData", Encoding.UTF8.GetBytes(value));
        var status = SecItemUpdate(query.Handle, attributes.Handle);
        if (status == NotFound)
        {
            query.Data("kSecValueData", Encoding.UTF8.GetBytes(value));
            status = SecItemAdd(query.Handle, nint.Zero);
        }
        Check(status);
    }

    public void Delete()
    {
        using var query = Query();
        var status = SecItemDelete(query.Handle);
        if (status != NotFound) Check(status);
    }

    private Dictionary Query()
    {
        var query = new Dictionary();
        query.Set("kSecClass", Constant("kSecClassGenericPassword"));
        query.Text("kSecAttrService", "cl.vertice.Equipos.Referencias.RealIot");
        query.Text("kSecAttrAccount", account);
        return query;
    }

    private static void Check(int status)
    {
        if (status != 0) throw new InvalidOperationException($"No se pudo acceder al Llavero de macOS (OSStatus {status}).");
    }
    private static nint Constant(string name) => Marshal.ReadIntPtr(NativeLibrary.GetExport(SecurityLibrary, name));

    private sealed class Dictionary : IDisposable
    {
        public nint Handle { get; } = CFDictionaryCreateMutable(nint.Zero, 0,
            NativeLibrary.GetExport(FoundationLibrary, "kCFTypeDictionaryKeyCallBacks"),
            NativeLibrary.GetExport(FoundationLibrary, "kCFTypeDictionaryValueCallBacks"));
        public void Set(string key, nint value) => CFDictionarySetValue(Handle, Constant(key), value);
        public void Text(string key, string value)
        {
            var text = CFStringCreateWithCString(nint.Zero, value, 0x08000100);
            try { Set(key, text); } finally { CFRelease(text); }
        }
        public void Data(string key, byte[] bytes)
        {
            var data = CFDataCreate(nint.Zero, bytes, bytes.Length);
            try { Set(key, data); } finally { CFRelease(data); System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes); }
        }
        public void Dispose() => CFRelease(Handle);
    }

    [DllImport(Security)] private static extern int SecItemCopyMatching(nint query, out nint result);
    [DllImport(Security)] private static extern int SecItemAdd(nint attributes, nint result);
    [DllImport(Security)] private static extern int SecItemUpdate(nint query, nint attributes);
    [DllImport(Security)] private static extern int SecItemDelete(nint query);
    [DllImport(Foundation)] private static extern nint CFDictionaryCreateMutable(nint allocator, nint capacity, nint keyCallbacks, nint valueCallbacks);
    [DllImport(Foundation)] private static extern void CFDictionarySetValue(nint dictionary, nint key, nint value);
    [DllImport(Foundation)] private static extern nint CFStringCreateWithCString(nint allocator, [MarshalAs(UnmanagedType.LPUTF8Str)] string text, uint encoding);
    [DllImport(Foundation)] private static extern nint CFDataCreate(nint allocator, byte[] bytes, nint length);
    [DllImport(Foundation)] private static extern nint CFDataGetLength(nint data);
    [DllImport(Foundation)] private static extern nint CFDataGetBytePtr(nint data);
    [DllImport(Foundation)] private static extern void CFRelease(nint value);
}

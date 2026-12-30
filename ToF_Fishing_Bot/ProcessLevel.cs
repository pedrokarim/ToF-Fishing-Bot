using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ToF_Fishing_Bot;

internal static class ProcessLevel
{
    [DllImport("kernel32.dll")]
    static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int id);
    [DllImport("advapi32.dll")]
    static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);
    [DllImport("advapi32.dll")]
    static extern bool GetTokenInformation(SafeAccessTokenHandle token, int kind, out int value, int size, out int length);

    // Seul le niveau d’élévation est demandé. Un état inconnu ne bloque pas la session.
    internal static bool? Elevated(int processId)
    {
        const uint queryLimitedInformation = 0x1000, tokenQuery = 8;
        const int tokenElevation = 20;
        using var process = OpenProcess(queryLimitedInformation, false, processId);
        if (process.IsInvalid || !OpenProcessToken(process, tokenQuery, out var token)) return null;
        using (token)
            return GetTokenInformation(token, tokenElevation, out int value, sizeof(int), out _) ? value != 0 : null;
    }
}

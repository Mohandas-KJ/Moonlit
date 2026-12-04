using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using ComTypes = System.Runtime.InteropServices.ComTypes;

namespace Moonlit.Services;

/// <summary>
/// Native Windows Credential Manager (Windows Vault) storage backed by advapi32.dll
/// CredWriteW / CredReadW / CredDeleteW APIs and DPAPI logon-session encryption.
/// </summary>
public sealed class WindowsCredentialVaultStore : ICredentialStore
{
    private const uint CRED_TYPE_GENERIC = 1;
    private const uint CRED_PERSIST_LOCAL_MACHINE = 2;
    private const int ERROR_NOT_FOUND = 1168;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public uint Flags;
        public uint Type;
        public IntPtr TargetName;
        public IntPtr Comment;
        public ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredWrite(ref CREDENTIAL credential, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredRead(string target, uint type, uint reservedFlag, out IntPtr credentialPtr);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredDelete(string target, uint type, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredFree", SetLastError = true)]
    private static extern void CredFree(IntPtr buffer);

    /// <inheritdoc />
    public bool WriteSecret(string targetName, string userName, string secret, string? comment = null)
    {
        if (string.IsNullOrWhiteSpace(targetName) || secret is null)
            return false;

        byte[] secretBytes = Encoding.Unicode.GetBytes(secret);
        IntPtr targetPtr = IntPtr.Zero;
        IntPtr userPtr = IntPtr.Zero;
        IntPtr commentPtr = IntPtr.Zero;
        IntPtr blobPtr = IntPtr.Zero;

        try
        {
            targetPtr = Marshal.StringToCoTaskMemUni(targetName);
            userPtr = Marshal.StringToCoTaskMemUni(string.IsNullOrWhiteSpace(userName) ? Environment.UserName : userName);
            if (!string.IsNullOrEmpty(comment))
            {
                commentPtr = Marshal.StringToCoTaskMemUni(comment);
            }

            if (secretBytes.Length > 0)
            {
                blobPtr = Marshal.AllocCoTaskMem(secretBytes.Length);
                Marshal.Copy(secretBytes, 0, blobPtr, secretBytes.Length);
            }

            var credential = new CREDENTIAL
            {
                Flags = 0,
                Type = CRED_TYPE_GENERIC,
                TargetName = targetPtr,
                Comment = commentPtr,
                CredentialBlobSize = (uint)secretBytes.Length,
                CredentialBlob = blobPtr,
                Persist = CRED_PERSIST_LOCAL_MACHINE,
                AttributeCount = 0,
                Attributes = IntPtr.Zero,
                TargetAlias = IntPtr.Zero,
                UserName = userPtr
            };

            if (!CredWrite(ref credential, 0))
            {
                var error = Marshal.GetLastWin32Error();
                SettingsService.Log($"CredWrite failed for target '{targetName}' with Win32 error {error}.");
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            SettingsService.Log($"Exception writing credential '{targetName}': {ex.Message}");
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secretBytes);

            if (blobPtr != IntPtr.Zero)
            {
                for (int i = 0; i < secretBytes.Length; i++)
                {
                    Marshal.WriteByte(blobPtr, i, 0);
                }
                Marshal.FreeCoTaskMem(blobPtr);
            }

            if (commentPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(commentPtr);
            if (userPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(userPtr);
            if (targetPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(targetPtr);
        }
    }

    /// <inheritdoc />
    public string? ReadSecret(string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName))
            return null;

        IntPtr credentialPtr = IntPtr.Zero;
        byte[]? secretBytes = null;

        try
        {
            if (!CredRead(targetName, CRED_TYPE_GENERIC, 0, out credentialPtr))
            {
                var error = Marshal.GetLastWin32Error();
                if (error != ERROR_NOT_FOUND)
                {
                    SettingsService.Log($"CredRead failed for target '{targetName}' with Win32 error {error}.");
                }
                return null;
            }

            var credential = Marshal.PtrToStructure<CREDENTIAL>(credentialPtr);
            if (credential.CredentialBlob == IntPtr.Zero || credential.CredentialBlobSize == 0)
                return null;

            secretBytes = new byte[credential.CredentialBlobSize];
            Marshal.Copy(credential.CredentialBlob, secretBytes, 0, secretBytes.Length);
            return Encoding.Unicode.GetString(secretBytes);
        }
        catch (Exception ex)
        {
            SettingsService.Log($"Exception reading credential '{targetName}': {ex.Message}");
            return null;
        }
        finally
        {
            if (secretBytes != null)
            {
                CryptographicOperations.ZeroMemory(secretBytes);
            }

            if (credentialPtr != IntPtr.Zero)
            {
                CredFree(credentialPtr);
            }
        }
    }

    /// <inheritdoc />
    public bool DeleteSecret(string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName))
            return false;

        try
        {
            if (CredDelete(targetName, CRED_TYPE_GENERIC, 0))
            {
                return true;
            }

            var error = Marshal.GetLastWin32Error();
            if (error == ERROR_NOT_FOUND)
            {
                return true;
            }

            SettingsService.Log($"CredDelete failed for target '{targetName}' with Win32 error {error}.");
            return false;
        }
        catch (Exception ex)
        {
            SettingsService.Log($"Exception deleting credential '{targetName}': {ex.Message}");
            return false;
        }
    }
}

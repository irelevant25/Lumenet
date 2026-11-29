using System.Runtime.InteropServices;
using System.Text;

namespace DmxBox.Tests.Outputs;

/// <summary>
/// The serial port of an Open DMX USB on Linux, on a pseudo-terminal in place of the interface: its break is
/// begun and ended by the C library (System.IO.Ports has only a break of a quarter of a second there), and
/// the bytes of a frame come out on the other side as they were.
/// </summary>
public sealed class OpenDmxPortTests
{
    private const int ReadWrite = 2, NoControllingTerminal = 0x100;

    [Fact]
    public void OnLinuxTheBreakIsTheDesksAndTheBytesGoOut()
    {
        if (!OperatingSystem.IsLinux())
            return;

        int master = posix_openpt(ReadWrite | NoControllingTerminal);
        Assert.True(master >= 0, "No pseudo-terminal.");
        try
        {
            Assert.Equal(0, grantpt(master));
            Assert.Equal(0, unlockpt(master));
            byte[] name = new byte[128];
            Assert.Equal(0, ptsname_r(master, name, (nuint)name.Length));
            string device = Encoding.UTF8.GetString(name, 0, Array.IndexOf(name, (byte)0));

            using var port = new SerialOpenDmxPort(device);
            port.Open();
            port.SetBreak(true);
            port.SetBreak(false);
            port.Write([0, 11, 22, 33]);

            byte[] came = new byte[16];
            nint count = read(master, came, came.Length);
            Assert.Equal([0, 11, 22, 33], came[..(int)count]);
        }
        finally
        {
            close(master);
        }
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int posix_openpt(int flags);

    [DllImport("libc", SetLastError = true)]
    private static extern int grantpt(int handle);

    [DllImport("libc", SetLastError = true)]
    private static extern int unlockpt(int handle);

    [DllImport("libc", SetLastError = true)]
    private static extern int ptsname_r(int handle, byte[] name, nuint length);

    [DllImport("libc", SetLastError = true)]
    private static extern nint read(int handle, byte[] buffer, nint count);

    [DllImport("libc")]
    private static extern int close(int handle);
}

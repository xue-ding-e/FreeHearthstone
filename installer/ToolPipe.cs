using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace FreeHearthstone;

internal static class ToolPipe
{
    // .NET Framework wraps redirected pipes in buffered FileStreams. CopyToAsync without
    // flushing leaves small JSON-RPC messages buffered until EOF, deadlocking a real MCP client.
    private static void Pump(Stream source,Stream destination)
    {
        byte[] buffer=new byte[8192];
        int count;
        while ((count=source.Read(buffer,0,buffer.Length))>0)
        {
            destination.Write(buffer,0,count);
            destination.Flush();
        }
    }
    internal static int Forward(Process child)
    {
        _=Task.Run(()=>{
            try { Pump(Console.OpenStandardInput(),child.StandardInput.BaseStream); }
            catch(Exception e) when(e is IOException or InvalidOperationException) {}
            finally { try {child.StandardInput.Close();} catch(Exception) {} }
        });
        Pump(child.StandardOutput.BaseStream,Console.OpenStandardOutput());
        child.WaitForExit();
        return child.ExitCode;
    }
}

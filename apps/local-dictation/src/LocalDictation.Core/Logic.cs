using System.Diagnostics;
using System.Text;

namespace LocalDictation.Core;
public sealed record TranscriptionOptions(string Executable,string Model,string Audio,string Language,string Prompt);
public sealed record TranscriptionResult(string Text,string? CleanupWarning);

public static class Transcription
{
    public static IReadOnlyList<string> Arguments(TranscriptionOptions options,string outputBase)
    {
        if(options.Language is not ("auto" or "en" or "vi") || options.Prompt.Length>500 || options.Prompt.Any(char.IsControl))
            throw new ArgumentException("Choose auto/en/vi and a vocabulary prompt up to 500 printable characters.");
        var args=new List<string>{"-m",options.Model,"-f",options.Audio,"-l",options.Language,"-nt","-otxt","-of",outputBase};
        string prompt=AsciiPrompt(options.Prompt);
        if(prompt.Length>0){args.Add("--prompt");args.Add(prompt);}
        return args.AsReadOnly();
    }
    /// <summary>
    /// whisper-cli on Windows reads its arguments in the ANSI code page, so Vietnamese letters such as ạ, ố or ả arrive
    /// as "?" and whisper then writes "Ph?m Qu?c B?o" (measured 2026-12-17, build b5907). The prompt is therefore sent
    /// without diacritics ("Pham Quoc Bao"); the glossary turns that spoken form back into the written name.
    /// Characters that have no ASCII base letter are dropped.
    /// </summary>
    public static string AsciiPrompt(string prompt)
    {
        var sb=new StringBuilder(prompt.Length);
        foreach(char c in prompt.Normalize(NormalizationForm.FormD))
        {
            if(System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.NonSpacingMark)continue;
            char a=c switch{'đ'=>'d','Đ'=>'D',_=>c};
            if(a<128)sb.Append(a);
        }
        return string.Join(' ',sb.ToString().Split(' ',StringSplitOptions.RemoveEmptyEntries));
    }
    private static string ValidateFile(string value,string extension,long max)
    {
        if(!Path.IsPathFullyQualified(value)||(OperatingSystem.IsWindows()&&value.StartsWith(@"\\",StringComparison.Ordinal))||
           !Path.GetExtension(value).Equals(extension,StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a full local "+extension+" path.");
        string full=Path.GetFullPath(value);
        var info=new FileInfo(full);
        if(OperatingSystem.IsWindows()&&new DriveInfo(info.Directory!.Root.FullName).DriveType!=DriveType.Fixed)
            throw new ArgumentException("Use a fixed local drive.");
        for(DirectoryInfo? dir=info.Directory;dir is not null;dir=dir.Parent)
            if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked directories are unsupported.");
        if(!info.Exists||info.Length<1||info.Length>max||(info.Attributes&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Missing, linked or oversized "+extension+" file.");
        return full;
    }
    private static async Task Drain(StreamReader reader,CancellationToken token)
    {
        char[] buffer=new char[4096];
        while(await reader.ReadAsync(buffer.AsMemory(),token)>0)token.ThrowIfCancellationRequested();
    }
    private static async Task<string> ReadResult(string path,CancellationToken token)
    {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected linked transcript.");
        await using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,4096,FileOptions.Asynchronous);
        if(file.Length>1_000_000)throw new IOException("Transcript exceeds supported size.");
        byte[] bytes=new byte[checked((int)file.Length)];
        await file.ReadExactlyAsync(bytes,token);
        if(file.ReadByte()!=-1)throw new IOException("Transcript changed during read.");
        return new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF').Trim();
    }
    public static async Task<TranscriptionResult> Run(TranscriptionOptions input,CancellationToken cancellation=default)
    {
        cancellation.ThrowIfCancellationRequested();
        string exe=ValidateFile(input.Executable,".exe",500_000_000);
        if(!Path.GetFileName(exe).Equals("whisper-cli.exe",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Select a trusted whisper-cli.exe installation.");
        string model=ValidateFile(input.Model,".bin",8_000_000_000);
        string audio=ValidateFile(input.Audio,".wav",100_000_000);
        var options=input with { Executable=exe,Model=model,Audio=audio };
        _=Arguments(options,"unused");
        var temp=Directory.CreateTempSubdirectory("foundry-dictation-");
        string outputBase=Path.Combine(temp.FullName,"transcript"), resultPath=outputBase+".txt";
        string? cleanupWarning=null;
        string result="";
        try
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(TimeSpan.FromMinutes(15));
            var start=new ProcessStartInfo { FileName=exe,WorkingDirectory=Path.GetDirectoryName(exe)!,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8 };
            foreach(string arg in Arguments(options,outputBase))start.ArgumentList.Add(arg);
            using var process=new Process{StartInfo=start};
            if(!process.Start())throw new IOException("Could not start the selected engine.");
            try
            {
                await Task.WhenAll(process.WaitForExitAsync(timeout.Token),Drain(process.StandardOutput,timeout.Token),Drain(process.StandardError,timeout.Token));
                if(process.ExitCode!=0)throw new IOException("Transcription engine failed (exit "+process.ExitCode+"). No engine log retained.");
                if(!File.Exists(resultPath))throw new IOException("Engine did not create the expected transcript.");
                result=await ReadResult(resultPath,timeout.Token);
                timeout.Token.ThrowIfCancellationRequested();
            }
            catch
            {
                try { if(!process.HasExited)process.Kill(entireProcessTree:true); }
                catch(Exception ex)when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException){}
                throw;
            }
        }
        finally
        {
            try
            {
                if((File.GetAttributes(temp.FullName)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected linked output directory.");
                File.Delete(resultPath);
                Directory.Delete(temp.FullName,false);
            }
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException)
            {cleanupWarning="Temporary files may remain in "+temp.FullName+"; inspect and remove manually.";}
            if(cleanupWarning is not null && result.Length==0)
                throw new IOException(cleanupWarning);
        }
        return new(result,cleanupWarning);
    }
}

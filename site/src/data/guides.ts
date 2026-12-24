// en-US source for the troubleshooting guides at /windows/guides/<path>/. A guide answers one
// problem people search for that a listed app also handles. Every statement must be backed by a
// recorded test in the app's PRODUCT.md or by the linked vendor page.
//
// Text may use <em>, <strong>, and `backticks` for commands and values, which are never translated.
// Translations are keyed by localizeGuide() below. Keep ids and paths stable once published.
// Imported by Node scripts with type stripping: keep this file free of imports.

export type Block =
  | { readonly kind: 'p'; readonly text: string }
  | { readonly kind: 'list'; readonly items: readonly string[] }
  /** A command or its output, shown exactly as typed. `caption` is translated, `code` is not. */
  | { readonly kind: 'code'; readonly caption: string; readonly code: string }
  | { readonly kind: 'table'; readonly head: readonly string[]; readonly rows: readonly (readonly string[])[] };

export interface GuideSection {
  readonly id: string;
  readonly heading: string;
  readonly blocks: readonly Block[];
}

export interface Guide {
  readonly id: string;
  /** Public URL segment under /windows/guides/. Never change it once published. */
  readonly path: string;
  /** The listed app that handles the same problem. */
  readonly appId: string;
  readonly published: string;
  /** Page title and link text. */
  readonly title: string;
  readonly h1: string;
  readonly description: string;
  readonly lede: string;
  readonly sections: readonly GuideSection[];
  /** What the app does about this problem, and what it does not. */
  readonly appNote: string;
  readonly sources: readonly { readonly name: string; readonly url: string }[];
}

export const guides: readonly Guide[] = [
  {
    id: 'port-10013',
    path: 'socket-access-forbidden-10013',
    appId: 'port-lens',
    published: '2026-12-24',
    title: 'Fix Error 10013: Socket Access Forbidden',
    h1: '“An attempt was made to access a socket in a way forbidden by its access permissions”',
    description:
      'Windows error 10013 on a port that looks free? Find out in two commands whether the port is reserved, held by another program or blocked, then free it.',
    lede: 'This is Windows error 10013. When a server fails to start with it, Windows refused the port. Often no program is using that port: Windows has reserved it, and `netstat` does not show reservations. Two commands tell you which case you have.',
    sections: [
      {
        id: 'names',
        heading: 'The same error under other names',
        blocks: [
          {
            kind: 'list',
            items: [
              'Node.js: `listen EACCES: permission denied 0.0.0.0:3000`',
              'Python: `PermissionError: [WinError 10013]`',
              'Docker: `Ports are not available`, followed by the sentence above',
              'Windows Sockets: `WSAEACCES`',
            ],
          },
          { kind: 'p', text: 'Error 10048, “Only one usage of each socket address is normally permitted”, is a different case: another program already has exactly that address and port. Go straight to step 2.' },
        ],
      },
      {
        id: 'reserved',
        heading: '1. Is the port reserved?',
        blocks: [
          { kind: 'code', caption: 'Run in Command Prompt or PowerShell. No administrator rights are needed.', code: 'netsh interface ipv4 show excludedportrange protocol=tcp' },
          {
            kind: 'code',
            caption: 'Example output',
            code: 'Start Port    End Port\n----------    --------\n      5985        5985\n     49677       49776\n     50000       50059     *\n\n* - Administered port exclusions.',
          },
          {
            kind: 'list',
            items: [
              '<strong>Your port is inside a row without an asterisk.</strong> This is the cause. Windows or one of its components, such as the network service behind containers and WSL, holds the range. Go to “Free a reserved port”.',
              '<strong>Your port is inside a row with an asterisk.</strong> This is probably not the cause. An administrator or a setup program set it aside, and in our test ordinary programs could still open it.',
              '<strong>Your port is in no row.</strong> Go to step 2.',
            ],
          },
          { kind: 'p', text: 'If your server uses an IPv6 address such as `::1`, run the command again with `ipv6`. For a UDP server, use `protocol=udp`.' },
        ],
      },
      {
        id: 'listener',
        heading: '2. Is another program using it?',
        blocks: [
          { kind: 'code', caption: 'Replace 3000 with your port.', code: 'netstat -ano | findstr :3000' },
          { kind: 'p', text: 'Look only at lines whose second column ends in exactly `:3000`. The command also finds longer numbers such as 30001, and programs that are merely connected to port 3000 elsewhere. The last column is the process ID. To see its name, put that number in place of 1234:' },
          { kind: 'code', caption: 'Name the program', code: 'tasklist /fi "PID eq 1234"' },
          { kind: 'p', text: 'If the process ID is 4, the port usually belongs to the web service built into Windows, which IIS and other programs share. This command lists the addresses it serves and the programs behind them:' },
          { kind: 'code', caption: 'Run as administrator', code: 'netsh http show servicestate view=requestq' },
          { kind: 'p', text: 'Close or reconfigure the program that has the port, or give your server another one.' },
        ],
      },
      {
        id: 'outgoing',
        heading: '3. Did the error appear while connecting out?',
        blocks: [
          { kind: 'p', text: 'If the program was connecting to another computer rather than starting a server, look at the firewall and security software. In our test, a Windows Firewall rule that blocked an outgoing port produced the same error 10013.' },
        ],
      },
      {
        id: 'free',
        heading: 'Free a reserved port',
        blocks: [
          { kind: 'p', text: '<strong>The simplest fix is another port.</strong> Pick one outside every row from step 1. It changes nothing in Windows and needs no administrator rights. Running your server as administrator does not help: our test did, and Windows still refused the port.' },
          { kind: 'p', text: '<strong>To get the original port back,</strong> restart the Windows NAT service, which gives up the ranges it took. This briefly cuts the network of containers, WSL and virtual machines, so stop them first.' },
          { kind: 'code', caption: 'Release the ranges (Command Prompt, as administrator)', code: 'net stop winnat\nnet start winnat' },
          { kind: 'p', text: 'Run step 1 again to check. Windows may take other ranges later, so the port can be lost again.' },
          { kind: 'p', text: '<strong>To keep one port for yourself,</strong> set it aside while the service is stopped. If the port is still inside a reserved range, the middle command fails and says the file is being used by another process.' },
          { kind: 'code', caption: 'Set port 3000 aside (Command Prompt, as administrator)', code: 'net stop winnat\nnetsh interface ipv4 add excludedportrange protocol=tcp startport=3000 numberofports=1\nnet start winnat' },
          { kind: 'code', caption: 'Undo it later (Command Prompt, as administrator)', code: 'netsh interface ipv4 delete excludedportrange protocol=tcp startport=3000 numberofports=1' },
        ],
      },
      {
        id: 'again',
        heading: 'If low ports such as 3000 or 8080 keep getting reserved',
        blocks: [
          { kind: 'p', text: 'Windows normally hands out temporary ports from 49152 upward. If that start was changed to a low number, reserved ranges can land on the ports developers use.' },
          { kind: 'code', caption: 'Check where the range starts', code: 'netsh interface ipv4 show dynamicport tcp' },
          { kind: 'p', text: 'If the start port is not 49152, write down both numbers so that you can go back, then restore the default. Restart the PC afterwards. On a work PC, ask your IT team first: the range may have been changed on purpose.' },
          { kind: 'code', caption: 'Restore the default range (Command Prompt, as administrator)', code: 'netsh interface ipv4 set dynamicport tcp start=49152 num=16384' },
        ],
      },
      {
        id: 'tested',
        heading: 'What we tested',
        blocks: [
          {
            kind: 'table',
            head: ['Case', 'Result', 'Listed by netstat'],
            rows: [
              ['Port in a range a program reserved', 'Error 10013', 'No'],
              ['Port in a row with an asterisk', 'Opens normally', 'No'],
              ['Another program has the same address and port', 'Error 10048', 'Yes'],
              ['Another program has the port on all addresses for itself only; you open 127.0.0.1', 'Error 10013', 'Yes'],
              ['The web service built into Windows has the port', 'Error 10013', 'Yes, process ID 4'],
              ['A firewall rule blocks the outgoing connection', 'Error 10013', 'Not checked'],
            ],
          },
          { kind: 'p', text: 'Run on 24 December 2026 on two cloud machines, Windows 11 on ARM64 and Windows Server 2025 on x64, with the same results. Restarting the NAT service released two blocks of 100 ports on each. Not tested: Docker Desktop, WSL, a home PC, whether a port set aside stays yours after the NAT service starts again, or whether settings survive a restart.' },
        ],
      },
    ],
    appNote:
      '{app} is a free Windows 11 app that reads the lists from steps 1 and 2 for you: type a port and it reports whether the port is reserved, in use or free of visible conflicts, and says so when it cannot tell. It never changes a setting or closes a program. It does not inspect firewall rules. Version 1.0.0 has two known mistakes: it counts rows with an asterisk as reserved, and for process ID 4 it names error 10048 instead of 10013.',
    sources: [
      { name: 'Stack Overflow: the Docker form of this error', url: 'https://stackoverflow.com/questions/65272764' },
      { name: 'Microsoft: Windows Sockets error codes', url: 'https://learn.microsoft.com/en-us/windows/win32/winsock/windows-sockets-error-codes-2' },
      { name: 'Microsoft: netsh interface commands', url: 'https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/netsh-interface' },
      { name: 'Microsoft: default dynamic port range', url: 'https://learn.microsoft.com/en-us/troubleshoot/windows-server/networking/default-dynamic-port-range-tcpip-chang' },
    ],
  },
  {
    id: 'kill-port',
    path: 'find-kill-process-using-port',
    appId: 'port-lens',
    published: '2026-12-25',
    title: 'Find and Kill a Process Using a Port on Windows',
    h1: 'Find and stop the program that uses a port on Windows',
    description:
      'Port 3000 or 8080 already in use? Find the program with one command, check its name, and stop only that one. Tested in cmd, PowerShell and Git Bash.',
    lede: 'Find the process ID, check which program it is, then stop it. The commands are below for Command Prompt, PowerShell and Git Bash. Be careful with one-line loops that do it all at once: in our test, one of them also closed an unrelated server and a program that was only connected to the port.',
    sections: [
      {
        id: 'cmd',
        heading: 'In Command Prompt',
        blocks: [
          { kind: 'p', text: 'These also work in PowerShell. None of them needs administrator rights for a program that you started yourself. Replace 3000 with your port, and keep the space after it.' },
          { kind: 'code', caption: '1. Find the process ID', code: 'netstat -ano | findstr LISTENING | findstr /c:":3000 "' },
          { kind: 'code', caption: 'Example output. The last number is the process ID.', code: '  TCP    0.0.0.0:3000           0.0.0.0:0              LISTENING       12345' },
          { kind: 'p', text: 'You may see two lines with the same process ID, one for IPv4 and one for IPv6. That is one program. Two different process IDs are two programs: check each one. Without `/c:` and the space, port 3000 also finds 30001. If Windows is not in English, the word LISTENING may be translated. Then use `netstat -ano | findstr /c:":3000 "` and look only at lines whose second column ends in `:3000` and whose third column is `0.0.0.0:0` or `[::]:0`.' },
          { kind: 'code', caption: '2. See which program it is', code: 'tasklist /fi "PID eq 12345"' },
          { kind: 'p', text: '<strong>Go on only if you recognise the name,</strong> such as your own server. If it is `System` or `svchost.exe`, it is part of Windows: do not use `taskkill`, and see the sections below. If it belongs to Docker or WSL, stop the container or the Linux server instead.' },
          { kind: 'code', caption: '3. Stop it', code: 'taskkill /pid 12345 /f' },
          { kind: 'p', text: '`/f` ends the program at once, without asking it to save anything. For a program with its own window, close the window instead. A server that runs in a terminal can be stopped there with Ctrl+C. Without `/f`, Windows refused to stop a Node.js server that shared a terminal: “This process can only be terminated forcefully”.' },
          { kind: 'p', text: 'The port was free again as soon as the program had stopped. You do not need to restart the PC.' },
        ],
      },
      {
        id: 'powershell',
        heading: 'In PowerShell',
        blocks: [
          { kind: 'code', caption: '1. See which program listens on the port', code: 'Get-Process -Id (Get-NetTCPConnection -LocalPort 3000 -State Listen).OwningProcess' },
          { kind: 'code', caption: '2. If you recognise the name, stop it. Use the Id from step 1.', code: 'Stop-Process -Id 12345' },
          { kind: 'p', text: 'Like `taskkill /f`, this ends the program at once, without saving anything. Keep `-State Listen` in step 1: without it, the list can include finished connections that belong to process 0. If step 1 shows two programs, they share the port on different addresses.' },
          { kind: 'p', text: '“No matching MSFT_NetTCPConnection objects found” means that nothing is listening on that TCP port.' },
        ],
      },
      {
        id: 'bash',
        heading: 'In Git Bash',
        blocks: [
          { kind: 'p', text: '`taskkill /pid` fails there with “Invalid argument/option”, because Git Bash turns `/pid` into a folder path. Type two slashes. `kill -9` with the number from `netstat` does not work either: it answers “No such process”.' },
          { kind: 'code', caption: 'Find the process ID', code: 'netstat -ano | grep LISTENING | grep ":3000 "' },
          { kind: 'code', caption: 'See which program it is', code: 'tasklist //fi "PID eq 12345"' },
          { kind: 'code', caption: 'If you recognise the name, stop it', code: 'taskkill //pid 12345 //f' },
        ],
      },
      {
        id: 'loop',
        heading: 'Why not to use the one-line loop',
        blocks: [
          { kind: 'p', text: 'Loops like this one are passed around in several forms. This form stops every process on every line that contains `:3000`, and never shows you a name.' },
          { kind: 'code', caption: 'Do not use this', code: 'for /f "tokens=5" %a in (\'netstat -aon ^| findstr :3000\') do taskkill /f /pid %a' },
          { kind: 'p', text: 'We ran it for port 3830 while three programs were open:' },
          {
            kind: 'table',
            head: ['Program', 'Should it stop?', 'What the loop did'],
            rows: [
              ['The server on port 3830', 'Yes', 'Stopped it'],
              ['A program connected to that server', 'No', 'Stopped it too'],
              ['Another server, on port 38301', 'No', 'Stopped it too'],
            ],
          },
          { kind: 'p', text: 'On your PC, the program connected to a development server is often the browser. Loops that first keep only the LISTENING lines spare connected programs, but a search for `:3000` still finds port 30001 as well.' },
        ],
      },
      {
        id: 'returns',
        heading: 'If the port is taken again right away',
        blocks: [
          { kind: 'p', text: 'Another program is starting the server again: a file watcher, a process manager or a Windows service. Find the program that started it, and stop that one. `/t` also stops everything it started.' },
          { kind: 'code', caption: 'The process ID of the program that started 12345 (PowerShell)', code: "(Get-CimInstance Win32_Process -Filter 'ProcessId = 12345').ParentProcessId" },
          { kind: 'p', text: 'Check its name with `tasklist`. Stop it only if you recognise it as your watcher or process manager, often `node.exe`. Do not stop a terminal, an editor, `explorer.exe`, `services.exe` or anything you do not know. If no program has that ID, the one that started your server has already closed.' },
          { kind: 'code', caption: 'Stop the parent and everything it started', code: 'taskkill /pid 6789 /t /f' },
          { kind: 'p', text: 'If the program is `svchost.exe`, it is a Windows service. This command names it. Do not end it with `taskkill`: several services can share one process, and some of them keep Windows running. Stop the one service in the Services app, or give your server another port.' },
          { kind: 'code', caption: 'Name the services in a process', code: 'tasklist /svc /fi "PID eq 12345"' },
        ],
      },
      {
        id: 'refused',
        heading: 'If Windows says “Access is denied”',
        blocks: [
          {
            kind: 'list',
            items: [
              '<strong>The program belongs to another user or runs as administrator.</strong> You can still see its process ID and name, but not stop it. If the name is your own server, open Command Prompt as administrator and try again. Do not do this for `svchost.exe` or a name you do not know.',
              '<strong>The process ID is 4.</strong> This is Windows itself, and `taskkill` cannot stop it, even as administrator. Often a program is using the web service built into Windows, as IIS does. If the command below lists your port, stop the program shown with it. If not, Windows uses the port for something else: give your server another one.',
            ],
          },
          { kind: 'code', caption: 'Run as administrator', code: 'netsh http show servicestate view=requestq' },
        ],
      },
      {
        id: 'nothing',
        heading: 'If no program is listed',
        blocks: [
          { kind: 'p', text: 'A UDP port has no LISTENING line. Look for it with this command:' },
          { kind: 'code', caption: 'UDP', code: 'netstat -ano -p udp | findstr /c:":3000 "' },
          { kind: 'p', text: 'If the port is in neither list and your server still cannot open it, look at the error. With 10013, `EACCES` or “forbidden by its access permissions”, Windows may have reserved the port, and there is no program to stop. The related guide below shows how to check.' },
        ],
      },
      {
        id: 'tested',
        heading: 'What we tested',
        blocks: [
          { kind: 'p', text: 'We ran these commands on 25 December 2026 on two cloud machines, Windows 11 on ARM64 and Windows Server 2025 on x64, with the same results. Each ran in the window it is listed under; the PowerShell ones ran in Windows PowerShell 5.1 and PowerShell 7. The servers were small Node.js programs. The watcher was a small script of our own. Not tested: Docker Desktop, WSL, a home PC, Windows in another language, and well-known watchers and process managers.' },
        ],
      },
    ],
    appNote:
      '{app} is a free Windows 11 app that does the finding for you: type a port and it names the program that has it, says whether the port is reserved instead, and says so when it cannot tell. It never closes a program, so you stop it yourself with the steps above. Version 1.0.0 has two known mistakes: it counts ports that an administrator set aside as reserved, though programs can open them, and for process ID 4 it names error 10048 instead of 10013.',
    sources: [
      { name: 'Stack Overflow: which process is listening on a port', url: 'https://stackoverflow.com/questions/48198' },
      { name: 'Stack Overflow: remove the process using a port', url: 'https://stackoverflow.com/questions/39632667' },
      { name: 'Microsoft: netstat', url: 'https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/netstat' },
      { name: 'Microsoft: taskkill', url: 'https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/taskkill' },
      { name: 'Microsoft: Get-NetTCPConnection', url: 'https://learn.microsoft.com/en-us/powershell/module/nettcpip/get-nettcpconnection' },
    ],
  },
  {
    id: 'which-command',
    path: 'which-command-windows',
    appId: 'path-lens',
    published: '2026-12-24',
    title: 'Windows Equivalent of which: Find What a Command Runs',
    h1: 'What is the Windows equivalent of the which command?',
    description:
      'Use where in Command Prompt and Get-Command in PowerShell to see which file a command runs, why the wrong version wins, and how to change the order.',
    lede: 'In Command Prompt it is `where`. In PowerShell it is `Get-Command`, because `where` means something else there. Both can list more than one match. The first line is usually the file that runs, but not always: we found three cases where `where` gives the wrong answer.',
    sections: [
      {
        id: 'cmd',
        heading: 'In Command Prompt: where',
        blocks: [
          { kind: 'code', caption: 'Replace git with your command.', code: 'where git' },
          { kind: 'p', text: 'It prints the full path of each match, in the order of your PATH. If nothing matches, it says “Could not find files for the given pattern(s)”.' },
          { kind: 'p', text: 'In a batch file, use `where /q git`. It prints nothing and sets the exit code: 0 if the command was found, 1 if not.' },
        ],
      },
      {
        id: 'powershell',
        heading: 'In PowerShell: Get-Command',
        blocks: [
          { kind: 'code', caption: 'Works in Windows PowerShell 5.1 and PowerShell 7. The first row is what runs.', code: 'Get-Command git -All | Format-Table CommandType, Name, Definition' },
          { kind: 'p', text: 'If a path is cut off, make the window wider and run it again. For the winning path alone, use the next command. An empty answer means that the name is a PowerShell alias or function, not a file.' },
          { kind: 'code', caption: 'Only the path', code: '(Get-Command git).Source' },
          {
            kind: 'list',
            items: [
              '<strong>`where git` prints nothing in PowerShell.</strong> There, `where` is a short name for a command that filters lists. Type `where.exe git` instead.',
              '<strong>`where.exe` does not see PowerShell’s own names.</strong> In Windows PowerShell 5.1, `curl` is a short name for `Invoke-WebRequest`, yet `where.exe curl` answers `C:\\Windows\\System32\\curl.exe`. `Get-Command` shows both. In PowerShell 7, `curl` runs the real program.',
            ],
          },
        ],
      },
      {
        id: 'order',
        heading: 'Why the wrong version runs',
        blocks: [
          { kind: 'p', text: 'Windows takes the first match and ignores the rest. The two shells do not search in the same order.' },
          {
            kind: 'list',
            items: [
              '<strong>Command Prompt looks in the current folder first,</strong> then in each PATH folder from the first to the last. PowerShell never looks in the current folder: type `.\\tool` to run a file there.',
              '<strong>System PATH entries come before your own.</strong> A new window gets the system list first and your user list after it. Moving a folder to the top of your user list cannot beat a copy in a system folder.',
              '<strong>An open window keeps its old PATH.</strong> After you install a program or edit PATH, open a new window. If your editor has a built-in terminal, restart the editor.',
            ],
          },
          { kind: 'code', caption: 'Or give the open PowerShell window the saved PATH. This drops anything added only to that window, such as an activated Python environment.', code: "$env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')" },
        ],
      },
      {
        id: 'fix',
        heading: 'Make the right version run',
        blocks: [
          {
            kind: 'list',
            items: [
              '<strong>Once:</strong> type the full path of the file you want. This changes nothing in Windows.',
              '<strong>Always:</strong> open Start, search for “environment variables” and open “Edit environment variables for your account”. Under the user variables select Path, choose Edit and move the folder of the right version above the other one.',
              '<strong>If the wrong copy is in the system list,</strong> reordering your own list cannot help. Use the full path, or have an administrator put the right folder above the wrong one in the system list. That affects every user of the PC.',
              '<strong>If you no longer need the old version,</strong> uninstall it rather than deleting its folder by hand.',
            ],
          },
          { kind: 'p', text: 'Before you change anything, choose “Edit text” in the same window, copy the whole line into a text file and choose Cancel, so that you can go back. Afterwards open a new window and check again.' },
        ],
      },
      {
        id: 'python',
        heading: 'If python opens the Microsoft Store',
        blocks: [
          { kind: 'p', text: 'Windows can have a placeholder named `python.exe` that only leads to the Store. `where.exe python` lists it like a real program. You can tell it by its folder:' },
          { kind: 'code', caption: 'The placeholder, as where shows it', code: 'C:\\Users\\you\\AppData\\Local\\Microsoft\\WindowsApps\\python.exe' },
          { kind: 'p', text: 'Run with an option such as `--version`, it answers “Python was not found; run without arguments to install from the Microsoft Store”. If this path is the only match and you get that message, Python is not installed or its folder is not in PATH. If a real Python is listed below it, turn the placeholder off in Settings > Apps > Advanced app settings > App execution aliases, or move the folder of the real one higher. Python from the Store or from the Python install manager uses the same folder, so leave the alias on if that is your copy.' },
        ],
      },
      {
        id: 'tested',
        heading: 'Where the answer and the shell disagree',
        blocks: [
          {
            kind: 'table',
            head: ['Case', 'Command Prompt runs', 'where lists first', 'PowerShell runs'],
            rows: [
              ['Two PATH folders have the command', 'The first', 'The first', 'The first'],
              ['The current folder also has it', 'The one in the current folder', 'The one in the current folder', 'The one in PATH'],
              ['One folder has mixed.cmd, mixed.exe and mixed.ps1', 'mixed.exe', 'mixed.cmd (wrong)', 'mixed.ps1'],
              ['The PATH folder is written in quotation marks', 'The file', 'Nothing (wrong)', 'Nothing: not recognized'],
              ['A file is named like a built-in command, such as dir.cmd', 'The built-in dir', 'dir.cmd (wrong)', 'Its own dir'],
            ],
          },
          { kind: 'p', text: 'We compared `Get-Command` with what PowerShell ran in rows one, three and four, and they agreed. For dir we only asked `Get-Command`. If a PATH folder is written in quotation marks, remove them: PATH does not need them, even for folders with spaces.' },
          { kind: 'p', text: 'Run on 24 December 2026 on two cloud machines, Windows 11 on ARM64 and Windows Server 2025 on x64, in Command Prompt, Windows PowerShell 5.1 and PowerShell 7.6, with the same results. The Python placeholder was present only on the second machine. Not tested: a home PC, other terminals, and the steps in the Settings and Environment Variables windows.' },
        ],
      },
    ],
    appNote:
      '{app} is a free Windows 11 app that works this out for you: type a command name and it names the file that a new Command Prompt or Windows PowerShell 5.1 window would run, and why the other copies lose. Paste the output of `where.exe` or `Get-Command` and it tells you if the open window still has an old PATH. When it cannot be sure, it says so. It never runs the command or changes your PATH. It does not cover PowerShell 7.',
    sources: [
      { name: 'Stack Overflow: an equivalent of which on the Windows command line', url: 'https://stackoverflow.com/questions/304319' },
      { name: 'Microsoft: where', url: 'https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/where' },
      { name: 'Microsoft: Get-Command', url: 'https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/get-command' },
      { name: 'Microsoft: how PowerShell chooses a command', url: 'https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_command_precedence' },
    ],
  },
  {
    id: 'not-recognized',
    path: 'not-recognized-internal-external-command',
    appId: 'path-lens',
    published: '2026-12-24',
    title: 'Fix “Is Not Recognized as an Internal or External Command”',
    h1: '“Is not recognized as an internal or external command, operable program or batch file”',
    description:
      'Windows says pip, git, npm, adb or another command is not recognized? Find out whether it is missing or just not in PATH, and fix it without damaging PATH.',
    lede: 'Windows looked for a program with that name and did not find one. Either it is not installed, or it is in a folder that is not in your PATH, the list of folders that Windows searches. First check the spelling, and that the command is meant for this window: instructions for Linux, macOS or PowerShell often fail in Command Prompt. Then take the steps in order and stop when the command works.',
    sections: [
      {
        id: 'names',
        heading: 'The same error under other names',
        blocks: [
          {
            kind: 'list',
            items: [
              'Command Prompt: `is not recognized as an internal or external command, operable program or batch file`',
              'Windows PowerShell 5.1: `is not recognized as the name of a cmdlet, function, script file, or operable program`',
              'PowerShell 7: `is not recognized as a name of a cmdlet, function, script file, or executable program`',
              'Batch files and build tools: error code `9009`',
            ],
          },
          { kind: 'p', text: 'Look at the name in the message. If it is only the first part of a path you typed, such as `C:\\Program`, go to “If the message stops in the middle of a path”. If commands such as `ping` fail too, go to “If ping, where or other Windows commands fail too”.' },
        ],
      },
      {
        id: 'window',
        heading: '1. Open a new window',
        blocks: [
          { kind: 'p', text: 'An open window keeps the PATH it started with. If you have just installed the program or changed PATH, open a new window and try again. If the terminal is part of an editor, restart the editor.' },
        ],
      },
      {
        id: 'shortcut',
        heading: '2. Try a command that needs no change to PATH',
        blocks: [
          {
            kind: 'list',
            items: [
              '<strong>pip:</strong> type `py -m pip` instead of `pip`, or `python -m pip` if `py` is missing. If you have several versions of Python, the two can use different ones; add `--version` to see which.',
              '<strong>A tool that belongs to a Node.js project,</strong> such as `react-scripts`, `ng` or `ts-node`: open the project folder, run `npm install` once, then put `npx` in front of the command. A project’s tools are stored inside the project, not in a PATH folder. If `npx` asks to install a package, answer n: the tool is not part of this project.',
              '<strong>A program in the current folder, in PowerShell:</strong> type `.\\tool` instead of `tool`. PowerShell does not search the current folder; Command Prompt does.',
            ],
          },
          { kind: 'p', text: 'If PowerShell says that running scripts is disabled, run the same command in Command Prompt.' },
        ],
      },
      {
        id: 'find',
        heading: '3. Find the program',
        blocks: [
          { kind: 'p', text: 'You need the folder that holds the program. Search the places where programs are usually installed. Use Command Prompt for these two, and replace Git and git.exe with yours. If you do not know how the file name ends, leave the ending off: `tool` also finds `tool.cmd`.' },
          { kind: 'code', caption: 'Installed for everyone', code: 'where /r "%ProgramFiles%\\Git" git.exe' },
          { kind: 'code', caption: 'Installed only for you', code: 'where /r "%LocalAppData%" git.exe' },
          { kind: 'p', text: 'If you do not know the folder name, search all of `"%ProgramFiles%"`. That took two to three minutes on our machines. “Could not find files for the given pattern(s)” means only that the program is not in that place. It can also be in `C:\\Program Files (x86)`, in your user folder or in a folder directly on `C:`. If you never installed it, install it from its maker’s site and go back to step 1.' },
          { kind: 'p', text: 'You may get several matches. Git, for example, has a copy in `cmd` that is meant for PATH, and others for its own use. Python and npm can name their folders themselves. If the program is not in the folder that Python names, pip may have installed it for you only; pip then shows the folder in a warning when it installs the package.' },
          { kind: 'code', caption: 'The folder for programs that came with a Python package, such as jupyter', code: 'python -c "import sysconfig; print(sysconfig.get_path(\'scripts\'))"' },
          { kind: 'code', caption: 'The folder for programs installed with npm install -g', code: 'npm prefix -g' },
        ],
      },
      {
        id: 'add',
        heading: '4. Add its folder to PATH',
        blocks: [
          {
            kind: 'list',
            items: [
              'Open Start, search for “environment variables” and open “Edit environment variables for your account”.',
              'Under the user variables select Path and choose Edit.',
              'Choose New and paste the folder, not the program: `C:\\Program Files\\Git\\cmd`, without quotation marks.',
              'Choose OK in every window. Then open a new Command Prompt or PowerShell window and try the command.',
            ],
          },
          { kind: 'p', text: '<strong>Do not use `setx PATH "%PATH%;..."`.</strong> It is often suggested, but `setx` cuts the text off at 1,024 characters. With a longer PATH, our test lost a folder that had been in the user list and never added the new one. `setx` printed a warning, saved the damaged list anyway and ended with “SUCCESS”. With a short PATH it copied the system folders into the user list.' },
        ],
      },
      {
        id: 'entry',
        heading: '5. If the folder is already in PATH',
        blocks: [
          { kind: 'p', text: 'Print the list that your window uses, one folder per line, and compare your entry with the real folder:' },
          { kind: 'code', caption: 'In PowerShell', code: "$env:Path -split ';'" },
          { kind: 'p', text: 'If it is not there, the window is older than your change: go back to step 1. If it is there, compare it with these cases:' },
          {
            kind: 'table',
            head: ['The entry', 'Command Prompt', 'PowerShell'],
            rows: [
              ['Names the program instead of its folder', 'Not recognized', 'Not recognized'],
              ['Has a space at the end', 'Not recognized', 'Not recognized'],
              ['Has a space at the start', 'Not recognized', 'Works'],
              ['Is in quotation marks', 'Works', 'Not recognized'],
              ['Runs into the next one because a semicolon is missing', 'Not recognized', 'Not recognized'],
              ['Ends in a backslash', 'Works', 'Works'],
              ['Has a space inside a folder name, no quotation marks', 'Works', 'Works'],
            ],
          },
          { kind: 'p', text: 'You cannot see a space at the end in this list. If everything else looks right, open the entry in the Environment Variables window, delete anything after the last letter and open a new window.' },
          { kind: 'p', text: 'The type of file matters too. PowerShell finds a script that ends in `.ps1`, but Command Prompt does not. Neither found a `.sh` file by its name alone.' },
        ],
      },
      {
        id: 'space',
        heading: 'If the message stops in the middle of a path',
        blocks: [
          { kind: 'p', text: 'The path contains a space, and Windows took the part before it for the command. Put the whole path in quotation marks. In PowerShell also type `&` in front, because otherwise it treats the path as text and not as a command.' },
          { kind: 'code', caption: 'Command Prompt', code: '"C:\\Program Files\\Git\\cmd\\git.exe" --version' },
          { kind: 'code', caption: 'PowerShell', code: '& "C:\\Program Files\\Git\\cmd\\git.exe" --version' },
        ],
      },
      {
        id: 'windows',
        heading: 'If ping, where or other Windows commands fail too',
        blocks: [
          { kind: 'p', text: 'Then `C:\\Windows\\System32` is probably missing from PATH. Commands that are part of Command Prompt, such as `echo`, still work. In the Environment Variables window, open Path under the system variables. If `%SystemRoot%\\System32` is missing, or is there and the commands still fail in a new window, add `C:\\Windows\\System32` with New. Keep the other entries, choose OK and open a new window. This needs an administrator.' },
          { kind: 'p', text: '<strong>If it happens only in one batch file,</strong> look for a line that sets `path` without `%PATH%` in the new value, such as `set path=C:\\data`. Windows treats `path` and `PATH` as the same name, so this line replaces the whole list. If the script only wanted to remember a folder, give that variable another name. Leave lines that add to `%PATH%` as they are.' },
        ],
      },
      {
        id: 'encoding',
        heading: 'If a batch file fails with unreadable characters',
        blocks: [
          { kind: 'p', text: 'If the message shows unreadable characters for the first line of the file, the file may be saved as UTF-16. Save it as UTF-8 instead.' },
        ],
      },
      {
        id: 'tested',
        heading: 'What we tested',
        blocks: [
          { kind: 'p', text: 'We ran these cases on 24 December 2026 on two cloud machines, Windows 11 on ARM64 and Windows Server 2025 on x64, in Command Prompt, Windows PowerShell 5.1 and PowerShell 7.6, with the same results. We used small test programs for the PATH entries and for paths with a space, and the npm package cowsay for `npx`. Not tested: a home PC, the steps in the Environment Variables window, `react-scripts`, `ng` and `ts-node` themselves, packages that pip installs for one user only, and a PC where PowerShell scripts are disabled.' },
        ],
      },
    ],
    appNote:
      '{app} is a free Windows 11 app that checks PATH for you: type the command, and it says whether a new Command Prompt or Windows PowerShell 5.1 window would find it, and names PATH entries that the shell ignores because of quotation marks or spaces. For Command Prompt, you can paste what `where.exe` answers in your window (in English), and it tells you if only that window has an old PATH. It does not search your disk for the program, install it or change PATH, and it does not cover PowerShell 7.',
    sources: [
      { name: 'Stack Overflow: pip is not recognized', url: 'https://stackoverflow.com/questions/23708898' },
      { name: 'Microsoft: setx and its limit of 1,024 characters', url: 'https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/setx' },
      { name: 'Microsoft: where', url: 'https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/where' },
      { name: 'npm: run a tool from a project with npx', url: 'https://docs.npmjs.com/cli/v11/commands/npx' },
    ],
  },
];

/** The guide with every translatable string passed through `tr(key, en)`. Commands, ids and URLs stay as they are. */
export function localizeGuide(g: Guide, tr: (key: string, en: string) => string): Guide {
  const k = (rest: string) => `guide.${g.id}.${rest}`;
  const block = (b: Block, key: string): Block => {
    switch (b.kind) {
      case 'p':
        return { ...b, text: tr(key, b.text) };
      case 'list':
        return { ...b, items: b.items.map((t, i) => tr(`${key}.${i}`, t)) };
      case 'code':
        return { ...b, caption: tr(`${key}.caption`, b.caption) };
      case 'table':
        return {
          ...b,
          head: b.head.map((t, i) => tr(`${key}.head.${i}`, t)),
          rows: b.rows.map((r, i) => r.map((t, j) => tr(`${key}.${i}.${j}`, t))),
        };
    }
  };
  return {
    ...g,
    title: tr(k('title'), g.title),
    h1: tr(k('h1'), g.h1),
    description: tr(k('description'), g.description),
    lede: tr(k('lede'), g.lede),
    sections: g.sections.map((s) => ({ ...s, heading: tr(k(`${s.id}.heading`), s.heading), blocks: s.blocks.map((b, i) => block(b, k(`${s.id}.${i}`))) })),
    appNote: tr(k('appNote'), g.appNote),
    sources: g.sources.map((s, i) => ({ ...s, name: tr(k(`source.${i}`), s.name) })),
  };
}

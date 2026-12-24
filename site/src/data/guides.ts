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

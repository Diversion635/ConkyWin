conkywin - desktop widgets for Windows 7+ (like Conky on Linux)
================================================================

WHAT IT IS
  A small program that draws widgets right on your desktop: CPU, RAM, disks,
  network, top processes, clock, weather, "now playing", audio visualizer,
  quick launcher. Every widget is just a text file (.conf). No installer.

REQUIREMENTS
  - Windows 7 SP1 or newer
  - .NET Framework 4.x (on Windows 7 you can install up to 4.8)

FILES IN THIS FOLDER
  conkywin.cs           source code (one file)
  build.bat             builds conkywin.exe
  conkywin.exe.config   .NET settings (keep it next to the exe)
  taskmgr.conf          ready widget: Task Manager (sections with dividers)
  clock.conf            ready widget: clock
  LICENSE               GNU GPL v3
  README.en.txt / README.ru.txt   this file
  DOCS.en.txt / DOCS.ru.txt       how to write your own widgets
  More ready-made widgets: conkywin-presets.zip

------------------------------------------------------------------
1. BUILD
------------------------------------------------------------------
  Double-click build.bat. Wait for the message "OK: conkywin.exe created".

  Notes:
  - Windows hides file extensions. A file shown as "conkywin.exe" with the type
    "XML Configuration" is really conkywin.exe.config. To see real names:
    Organize > Folder and search options > View >
    uncheck "Hide extensions for known file types".
  - If the build fails, the window waits for a key. Copy the error text.

------------------------------------------------------------------
2. RUN
------------------------------------------------------------------
  conkywin.exe                   loads EVERY *.conf from the program folder
  conkywin.exe a.conf b.conf     loads only these files

  - Changes in a .conf are applied automatically in about 2 seconds.
  - To stop all widgets:  taskkill /im conkywin.exe

------------------------------------------------------------------
3. AUTOSTART (Task Scheduler)
------------------------------------------------------------------
  Control Panel > Administrative Tools > Task Scheduler > Create Task...

  General     Name: conkywin. Choose "Run only when user is logged on".
  Triggers    New... > Begin the task: "At log on".
  Actions     New... > "Start a program"
                Program/script:     C:\Tools\conkywin\conkywin.exe
                Add arguments:      (leave EMPTY to load all .conf files)
                Start in:           C:\Tools\conkywin
  Conditions  Uncheck "Start the task only if the computer is on AC power".
  Settings    "If the task is already running": Do not start a new instance.
              Uncheck "Stop the task if it runs longer than...".

  "Start in" is important: it must be the program folder.

------------------------------------------------------------------
4. SEVERAL WIDGETS - NO CONFLICTS
------------------------------------------------------------------
  - Every .conf is a separate window with its own position, size and speed.
  - The same .conf can never run twice (a second start is ignored).
  - Widgets do not stack automatically: give each one its own gap_y / gap_x.
  - Best way: one process for all widgets (empty "Arguments"). It uses less
    memory and CPU than many separate processes.

------------------------------------------------------------------
5. LOW RESOURCE USE
------------------------------------------------------------------
  - A widget is redrawn only when its text actually changes.
  - No heavy libraries are loaded; memory is trimmed regularly.
  - The process runs with slightly lower priority.
  - Tips: update_interval = 2 or more for slow data; use ${execi 30 ...}
    instead of ${exec ...} for heavy commands.
  (Real numbers depend on your PC: look at "Private Working Set" in Task Manager.)

------------------------------------------------------------------
6. PROBLEMS
------------------------------------------------------------------
  Nothing appears      Check the .conf names, the "Start in" folder, and
                       conkywin.log (it appears next to the exe if there are errors).
  Widget is off-screen Check alignment, gap_x, gap_y, monitor in its .conf.
  Weather shows n/a    Needs internet and TLS 1.2. See conkywin.log.
  Top by CPU shows 0   Normal for the first few seconds (measuring).
  Cannot click icons   Widgets with block_icons = yes block clicks in their area.

LICENSE
  GNU GPL v3 or later (see LICENSE). Provided without any warranty.

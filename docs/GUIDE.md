# How to use PacSlotter

PacSlotter puts a WWE 2K19 character mod (a `.pac` file) into any slot you choose. It does the same thing as the slot import in Custom Character Tools (CCT) 2019, without needing CCT.

You give it a mod `.pac`, type a slot number, and it saves a new file called `ch<id>.pac` in the same folder as `PacSlotter.exe`. Your original mod file is never changed.

> The screenshots below are taken automatically by our CI on a real Windows machine, using the demo pac that ships with the tool. They show exactly what you will see.

## What you need

- Windows 10 or 11 (64-bit). Nothing else to install.
- A WWE 2K19 character mod `.pac` file (for example `ch79202_Victoria.pac`).
- The slot number you want to put it in. CCT lists slots in its main window; it is the 3-digit **Slot ID** (100 to 999).

## Step 1: Download

1. Go to the [Releases page](https://github.com/Console-Modding-Arena/WWE2K19-PacSlotter/releases/latest).
2. Download `PacSlotter-<version>-win-x64.zip`.
3. Right-click the zip, choose **Extract All**, and open the extracted folder.

You will see `PacSlotter.exe` and `ch79202_demo.pac`. The demo pac is not a real character; it is only there so you can try the tool.

![The PacSlotter folder](img/01-folder.png)

> If Windows shows "Windows protected your PC" the first time, click **More info**, then **Run anyway**. The exe is built from this repository's source by GitHub Actions.

## Step 2: Drop your mod onto PacSlotter.exe

Drag your mod `.pac` file and drop it **on top of** `PacSlotter.exe`. A window opens and asks for the slot number.

![PacSlotter asks for the slot](img/02-slot-prompt.png)

You can also double-click `PacSlotter.exe`, then drag the `.pac` into the window and press **Enter**.

## Step 3: Type the slot number

Type the 3-digit slot (here `500`) and press **Enter**.

![Slot typed](img/03-slot-typed.png)

## Step 4: Type the attire number

Type which attire this is, from `1` to `10`, and press **Enter**. Attire 1 is the main one.

![Attire typed](img/04-attire-typed.png)

## Step 5: Ring or Entrance

Type `R` for a ring attire or `E` for an entrance attire, and press **Enter**.

![Ring chosen](img/05-kind-typed.png)

## Step 6: Done

PacSlotter shows where it saved the file. Press **Enter** to close the window.

![Done](img/06-done.png)

The new file is next to `PacSlotter.exe`:

![The converted ch50002.pac](img/07-output.png)

## Step 7: Put it in the game

Copy the new `ch<id>.pac` to where you install character mods. CCT puts them in `<WWE 2K19 folder>\mods\CCT\characters\pac\ch\`, so if you already use CCT's mod setup, put it there.

## How the file name is made

The name is `ch` + slot + (attire − 1) + `2` for ring or `4` for entrance:

| Slot | Attire | Ring / Entrance | File |
|---|---|---|---|
| 500 | 1 | Ring | `ch50002.pac` |
| 500 | 1 | Entrance | `ch50004.pac` |
| 792 | 1 | Ring | `ch79202.pac` |
| 500 | 10 | Entrance | `ch50094.pac` |

## If the file already exists

If you convert into the same slot again, PacSlotter asks before replacing the old file. Type `Y` to replace it or `N` to keep it.

![Overwrite prompt](img/08-overwrite-prompt.png)

## Errors you might see

| Message | What it means |
|---|---|
| `That's not a valid answer, try again.` | The slot must be 100 to 999, the attire 1 to 10, and the type R or E. |
| `Not a WWE 2K19 character pac` | The file is not a 2K19 `.pac` (or it is damaged). Nothing was written. |
| `No character ID found at 0x80F` | It is a pac, but not a character (`ch`) pac. Nothing was written. |
| `The output would overwrite the input file itself` | Your mod is already named `ch<id>.pac` in the PacSlotter folder. Move it somewhere else first. |

## For power users: command line

```
PacSlotter.exe <file.pac> <slot> <attire> <ring|entrance>
PacSlotter.exe "C:\Mods\Victoria\ch79202_Victoria.pac" 500 1 ring
```

The exit code is `0` on success and `1` on an error, so you can use it in scripts.

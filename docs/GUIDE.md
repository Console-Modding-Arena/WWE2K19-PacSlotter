# How to use PacSlotter

PacSlotter puts WWE 2K19 character mods (`.pac` files) into any slot you choose. It does the same thing as the slot import in Custom Character Tools (CCT) 2019, without needing CCT.

You drop in one or more mod `.pac` files, choose a slot for each, and click **Convert**. PacSlotter saves a new `ch<id>.pac` for each one in the same folder as `PacSlotter.exe`. Your original mod files are never changed.

> The screenshots below are taken automatically by our CI on a real Windows machine, using the demo pacs. They show exactly what you will see.

## What you need

- Windows 10 or 11 (64-bit). Nothing else to install.
- One or more WWE 2K19 character mod `.pac` files (for example `ch79202_Victoria.pac`).
- The slot you want for each one: the 3-digit **Slot ID** (100 to 999) from CCT's slot list.

## Step 1: Download

1. Go to the [Releases page](https://github.com/Console-Modding-Arena/WWE2K19-PacSlotter/releases/latest).
2. Download `PacSlotter-<version>-win-x64.zip`.
3. Right-click the zip, choose **Extract All**, and open the extracted folder.

You will see `PacSlotter.exe` and a demo pac you can practise with. Demo pacs are not real characters; they only show how the tool works.

![The PacSlotter folder](img/01-folder.png)

> If Windows shows "Windows protected your PC" the first time, click **More info**, then **Run anyway**. The exe is built from this repository's source by GitHub Actions.

## Step 2: Open PacSlotter

Double-click `PacSlotter.exe`.

![The PacSlotter window](img/02-window.png)

## Step 3: Add your mods

Drag your mod `.pac` files from File Explorer and drop them on the window (or click **Browse…** and pick them). You can add several at once. You can also drop the files straight onto `PacSlotter.exe` to open it with them already listed.

Each file gets its own row. **Now:** shows the slot the mod is currently in. The attire and ring/entrance are filled in from that, so usually you only need to type the new slot.

![Two mods in the list](img/03-queued.png)

## Step 4: Type the slot for each mod

Click the **Slot** box in each row and type the 3-digit slot. Change **Attire** (1 to 10) or flip **Type** between Ring and Entrance if you need to.

The file name it will create appears on the right as you type (for example `ch50002.pac`).

![Slots typed](img/04-slots.png)

## Step 5: Convert

Click **Convert**. Each row shows **✔ Saved** when its file is written.

![Converted](img/05-done.png)

The new files are next to `PacSlotter.exe`. Click **Open folder** to go straight there.

![The converted files](img/06-output.png)

## Step 6: Put them in the game

Copy each new `ch<id>.pac` to where you install character mods. CCT puts them in `<WWE 2K19 folder>\mods\CCT\characters\pac\ch\`, so if you already use CCT's mod setup, put them there.

## How the file name is made

The name is `ch` + slot + (attire − 1) + `2` for ring or `4` for entrance:

| Slot | Attire | Type | File |
|---|---|---|---|
| 500 | 1 | Ring | `ch50002.pac` |
| 500 | 1 | Entrance | `ch50004.pac` |
| 610 | 3 | Entrance | `ch61024.pac` |
| 500 | 10 | Entrance | `ch50094.pac` |

## If the file already exists

If a file with that name is already in the PacSlotter folder, PacSlotter asks first. **Replace** overwrites it; **Keep old file** leaves it alone and skips that row.

![Replace or keep](img/07-overwrite.png)

## Files that can't be used

Anything that isn't a WWE 2K19 character pac is left out of the list, and a yellow note says why. Nothing is written for it.

![A skipped file](img/08-skipped.png)

## What the messages mean

| Message | What to do |
|---|---|
| `Enter a slot (100-999)` / `Slot must be 100-999` | Type a 3-digit slot in that row. **Convert** stays off until every row has one. |
| `Same as another row: chXXXXX.pac` | Two rows would make the same file. Change the slot, attire or type in one of them. |
| `This would overwrite the file itself` | That mod is already named `ch<id>.pac` inside the PacSlotter folder. Move it somewhere else and add it again. |
| `Not a WWE 2K19 character pac` | The file isn't a 2K19 `.pac`, or it is damaged. |
| `No character ID found at 0x80F` | It is a pac, but not a character (`ch`) pac. |
| `✖ The file is gone (moved or deleted?)` | The mod was moved after you added it. Remove the row and add the file again. |

## For power users: command line

PacSlotter can also run without the window, for scripts:

```
PacSlotter.exe <file.pac> <slot> <attire> <ring|entrance>
PacSlotter.exe "C:\Mods\Victoria\ch79202_Victoria.pac" 500 1 ring
```

Exit codes: `0` saved, `1` error, `2` skipped because the output file already exists (the command line never overwrites; use the window to replace files).

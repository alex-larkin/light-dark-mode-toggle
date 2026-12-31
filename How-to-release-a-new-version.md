# Making a new release of Light Dark Mode Toggle

## 1. Set the version number
1. Make sure all the changes for this release are committed.
2. In GitHub Desktop, choose the `light-dark-mode-toggle` repository.
   Click **Fetch origin**, then **Pull origin** if it appears.
3. Open `src/LightDarkToggle/LightDarkToggle.csproj` in your editor.
4. Change `<Version>2.0.0</Version>` to the new number and save.
   - Bug fix: `2.0.1`
   - New feature: `2.1.0`
   - Big or breaking change: `3.0.0`
5. In GitHub Desktop, commit it with a summary like `Version 2.0.1`.

## 2. Tag and push
1. Open the **History** tab.
2. Right-click the newest commit and choose **Create Tag...**
3. Name it `v` plus the version, such as `v2.0.1`. It must match exactly.
4. Click **Push origin**. This sends the commit and the tag.

## 3. Wait for the build
1. On GitHub, open the **Actions** tab.
2. Wait for the **Release** run to get a green check mark.

## 4. Publish
1. Open the **Releases** page.
2. Find the new version, marked **Draft**, and click the pencil icon.
3. Edit the release notes to say what changed.
4. Click **Publish release**.

## 5. Check it
Download `LightDarkModeToggle.exe` from the release, double-click it,
and click **Update**. The title bar should show the new version.

## If something goes wrong
- **Don't use "Draft a new release".** The build creates the draft itself,
  and fails if a release for that tag already exists.
- **The build failed for a temporary reason:** open the run and click
  **Re-run jobs**.
- **The code or version number was wrong:** fix it, then release again
  with the next number.

*If the screenshot in the README should show the new version, retake it before step 2 so it's included in the release.
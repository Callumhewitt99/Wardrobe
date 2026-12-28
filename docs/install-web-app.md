# Install Threadkeep as a web app

Open Threadkeep at the same trusted HTTPS address you use in the browser. Use the published browser bundle and its API on the same origin. On a phone, follow the private network and certificate setup first. [Windows and iPhone hosting](windows-and-phone.md)

## Add it to your device

- On iPhone or iPad, open the app in Safari. Open Share, choose **Add to Home Screen**, enable **Open as Web App** if offered, and choose **Add**. Launch Threadkeep from the Home Screen. [Apple Safari instructions](https://support.apple.com/guide/iphone/bookmark-a-website-iph42ab2f3a7/ios)
- In desktop Chrome, use the install icon if shown, or open **More → Cast, save, and share → Install page as app**. [Chrome web apps](https://support.google.com/chrome/answer/9658361)
- In desktop Edge, use the install icon if shown, or open **Settings and more → More tools → Apps → Install this site as an app**. [Edge web apps](https://support.microsoft.com/en-gb/edge/install-manage-or-uninstall-apps-in-microsoft-edge)
- On Android, use the browser’s **Install** or **Add to Home Screen** command where supported. Browser support and menu labels vary. [Browser install support](https://developer.mozilla.org/en-US/docs/Web/Progressive_web_apps/Guides/Making_PWAs_installable)

Open the app from its icon and sign in if prompted. The installation belongs to the HTTPS origin where you installed it. If the server address or port changes, open the new trusted address and install it there. An installation requires access to your own host on launch and during use. Installed windows use the same HTTPS sign-in and protected image endpoints as the equivalent browser page.

## Deploy the installation assets

The Angular asset configuration copies the manifest and brand icons into the browser output alongside index.html. Publish the complete output so that /manifest.webmanifest and the named icon URLs resolve over the same HTTPS origin. The manifest defines a stable root identity and start URL for each origin. The API serves those exact public asset paths with their manifest or PNG content types. Private data directories and authenticated APIs continue to use their existing boundaries.

This slice uses browser-managed installation and stays connected to the host. It adds no service worker or offline wardrobe storage. Removing the installed app is a browser or device action. Sign out on a shared device before removing the icon.

## Owner verification

Use the published bundle on the target Windows PC and the actual phone with trusted HTTPS. Install from the browser menu, confirm the Threadkeep name and icon, then open from the app launcher or Home Screen. Confirm sign-in, sign-out, protected image access, and launch after closing the app. Confirm that losing access to the host leaves private content unavailable on a fresh launch. These device and runtime checks remain pending. [Implementation status](IMPLEMENTATION_STATUS.md)

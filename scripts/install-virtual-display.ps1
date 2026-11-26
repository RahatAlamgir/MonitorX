# Optional: a real "extended" 2nd screen on Windows needs a virtual display driver.
# MonitorX does not bundle one. This opens the project page of an open-source driver so you can install it yourself
# (it needs administrator rights and Windows will ask you to approve the driver).
#
# Without it MonitorX still works, but it can only MIRROR a screen you already have.

Start-Process 'https://github.com/VirtualDrivers/Virtual-Display-Driver/releases'
Write-Host @'
1. Download the latest installer / zip from the page that just opened and follow its instructions.
2. After install, open Windows Settings -> System -> Display. A new screen should appear.
3. Set it to "Extend these displays" and pick its resolution (for example 1920 x 1080).
4. In MonitorX choose "Automatic" or pick that screen in "Screen to send".
'@

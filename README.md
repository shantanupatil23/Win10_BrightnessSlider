

# Win10_BrightnessSlider

[![Downloads](https://img.shields.io/github/downloads/blackholeearth/Win10_BrightnessSlider/total.svg)](https://github.com/blackholeearth/Win10_BrightnessSlider/releases/latest)

this app puts a Monitor Brightness icon into Taskbar Tray. So you can access it with 1 click.
targeting laptops. 

* **supported os**:  win7 , win8 , win10 , win11  - [**Download**](https://github.com/blackholeearth/Win10_BrightnessSlider/releases)  -  [**ChangeLog**](https://github.com/blackholeearth/Win10_BrightnessSlider/releases)  
 
* **requirements**: 
  * [.Net Framework 4.7.2](https://dotnet.microsoft.com/en-us/download/dotnet-framework/thank-you/net472-offline-installer) (win7 may need to install)
  * for ddci monitors, ([enable ddci on monitor menu](enable%20ddc-ci.jpg?raw=true)
)
  * install/update your graphic driver 



-------------------
**DONATE** -  **via bitcoin:** 1A2CcDwWJ9MLuZaGUy5izNTZdWVnrQ9hWh

   bitcoin QR Code: 

   ![alt text](send_bitcoinQR.png?raw=true)

--------------------

#### Star Velocity
 [![Sparkline](https://stars.medv.io/blackholeearth/Win10_BrightnessSlider.svg)](https://stars.medv.io/blackholeearth/Win10_BrightnessSlider)


#### Features

* Supports ddc/ci monitors 
* Seperate Sliders For Multiple Monitors
* Volume like Slider to Change Monitor Brightness
* Option to Run At Startup
* Ability to *"Rescan/Detect Monitor"* after a Monitor Plugged in/out
* Native Windows 11 Acrylic backdrop (`DWMSBT_TRANSIENTWINDOW`) with instant popup open (optional flyout animation toggle in tray menu / `settings.json`)
* Phone-driven **Auto Brightness** over Tailscale & localhost:
  * Built-in Windows HTTP receiver (default port `8766`, bound to Tailscale CGNAT + `127.0.0.1`) with shared bearer-token auth and a local Warm Paper Web UI (`Tray -> Auto Brightness -> Open Settings & Status (Web UI)`)
  * Piecewise log-interpolated lux-to-brightness curve, EMA smoothing, deadband/hysteresis, cooldown throttling, and automatic manual-override pause (default 30 min)
  * Native Kotlin Android companion app in `android-companion/` (sends `Sensor.TYPE_LIGHT` readings only while unlocked, Quick Settings tile, Tailscale/localhost-only cleartext HTTP policy)

#### Running Tests

* Windows auto-brightness unit tests (`.NET 8` console test runner):
  ```powershell
  dotnet run --project Win10_BrightnessSlider.Tests
  ```
* Android companion unit tests:
  ```powershell
  cd android-companion
  .\gradlew.bat testDebugUnitTest
  ```

#### ScreenShots

|**.**|**.**|**.**| 
|:---:|:---:|:---:| 
| win11 | ![alt text](ss/ss2_win11.png)   ![alt text](ss/ss2_win11_li.png)  |   ![alt text](ss/ss-wifi.jpg)  |
| win10 | ![alt text](ss/ss1b.png)| ![alt text](/ss/ss2.png) |   
| win  |  <img width="450" src="ss/ss2_win11_customTheme.png" > |   win10 /11 custom Theme   |


#### NOTES   
* if slider was working. but suddenly (you plug/unplug monitor/MirrorScreen in any way) then screen act up weird for second.
 you CAN get error while trying to change birghtness, you gotta press "Detect monitor".  

#### **About VirusAlert**: 
   * you can submit *slider.exe* to microsoft yourself. please be proactive.. guys..
     * https://www.microsoft.com/en-us/wdsi/filesubmission

#### **Source Code**: 
   *  is uptodate right now. 

#### **Pull Request**: 
   * PR's are welcome, 
   * try to make changes as minimal as possible. 
   * if you add too much code, refactor your functions into another class. use it from there.




<p align="center">
  <img src="Assets/Settings/AndroidIcons/JuanTamadLegacy.png" width="128" alt="Juan wearing his salakot">
</p>

# Juan Tamad – The Anting-Anting Chronicles

> “Why couldn't they kidnap someone who lives closer?” — Juan

Juan would rather stay home. Instead, he's carrying a magical medallion across an island, and some of the most fearsome creatures in Filipino folklore want it back.

**Juan Tamad** is a 2D action platformer built in Unity for Android. Follow the story through illustrated comic panels, explore the island map, and fight your way from a burning village to the Mountain of Darkness.

## The journey

| Stage | Boss | Reward for clearing the stage |
| --- | --- | --- |
| ![Burning Bayan](Assets/JuanChronicles/Resources/Chronicles/Postcards/bayan.png) **Burning Bayan** | Tikbalang | Big Blast fires an explosive shot over a long distance. |
| ![Haunted Forest](Assets/JuanChronicles/Resources/Chronicles/Postcards/forest.png) **Haunted Forest** | Kapre | Piercing lets shots pass through enemies for eight seconds. |
| ![Long River](Assets/JuanChronicles/Resources/Chronicles/Postcards/river.png) **Long River** | Bakunawa | Burning gives Juan eight seconds of shots that set enemies alight. |
| ![Mountain of Darkness](Assets/JuanChronicles/Resources/Chronicles/Postcards/mountain.png) **Mountain of Darkness** | Mangkukulam | Discover one of two endings. |

You start with the **Anting-Anting Shield**, which blocks one hit. Choose a special ability before entering a stage. Each ability needs time to recharge, so save it for the right moment.

**Keep an eye on the island map.** Each region hides a key in one of three possible places. The locations can change between campaigns, and the keys you collect affect how Juan's story ends.

## Controls

| Action | Android | Keyboard |
| --- | --- | --- |
| Move | Drag the stick | W A S D |
| Aim and fire | Tap Attack to fire, or hold and drag to aim continuously | Arrow keys to aim, J to fire |
| Jump | Tap for a hop or hold to jump higher | Space |
| Dodge | Face a direction and tap Dodge | Left Shift |
| Use equipped ability | Tap Special when ready | K |
| Pause | Tap Pause | Esc |

Use the controls menu to practice each move and reposition the touch buttons. The game saves campaign progress locally and includes checkpoints during stages.

## Run the game in Unity

1. Clone this repository and open its root folder in Unity Hub with **Unity 6000.6.4f1**.
2. Wait for Unity to import the assets and resolve the packages.
3. Open [Bootstrap.unity](Assets/JuanChronicles/Scenes/Bootstrap.unity) and press **Play**.

## Build an Android APK

Install **Android Build Support**, **Android SDK & NDK Tools**, and **OpenJDK** for the same editor version in Unity Hub. Switch the active build platform to Android, then run **Juan Tamad → Validate campaign** followed by **Juan Tamad → Build Android APK**.

Unity writes the APK to `Builds/Android/JuanTamad.apk`. The Android build targets ARM64 devices running Android 8.0 or later.

package io.github.asseral1012.threeward.playtest

import android.graphics.Rect
import android.os.Build
import android.view.KeyEvent
import android.widget.EditText
import androidx.test.platform.app.InstrumentationRegistry
import androidx.test.uiautomator.By
import androidx.test.uiautomator.BySelector
import androidx.test.uiautomator.Direction
import androidx.test.uiautomator.StaleObjectException
import androidx.test.uiautomator.UiDevice
import androidx.test.uiautomator.UiObject2
import androidx.test.uiautomator.Until
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TestWatcher
import org.junit.runner.Description
import java.util.regex.Pattern

/**
 * Walks through the whole app and checks that every screen shows what it should. It takes a picture
 * of each step (black in the release build, which forbids them).
 *
 * playtest.sh starts it, on a test phone with nothing in Threeward yet. It puts the files that are
 * needed into the folder "playtest" on the phone, and fetches the pictures from there. The vault is
 * tests/fixture-vault.pv with its public 12 words from tests/fixture.json: made-up data, nothing real.
 */
class PlayTest {
    private val phone = UiDevice.getInstance(InstrumentationRegistry.getInstrumentation())
    private val words = "robot update wood buffalo behind later dismiss loyal brass trust eye shadow"
    private var steps = 0

    @get:Rule
    val stopped = object : TestWatcher() {
        override fun failed(e: Throwable, description: Description) = picture("stopped-here")
    }

    @Test
    fun wholeApp() {
        // ---- bringing the vault over ----
        openApp()
        step("first-screen", "Choose your vault file")
        tap("About Threeward")
        step("about", "Version 1.0", "GNU General Public License")
        phone.pressBack()
        choose("vectors.json", FIRST_TIME)
        step("not-a-vault", "That is not a Threeward file")
        choose("vault.pv", FIRST_TIME)
        step("twelve-words", "Type the 12 words")

        // ---- the 12 words, then a PIN ----
        press { box(0) }
        until("the keyboard is open") { "mInputShown=true" in shell("dumpsys input_method") }
        step("keyboard-open", "Your 12 words")
        box(0).text = words.replace("robot", "robit")
        tap("Open my vault")
        step("typo-is-named", "Word 1 (\"robit\")")
        leaveAndComeBack()
        press { box(0) }
        phone.pressKeyCode(KeyEvent.KEYCODE_Z, KeyEvent.META_CTRL_ON) // undo
        Thread.sleep(1000)
        gone("robit")
        step("typed-words-are-gone-after-leaving", "Type the 12 words")
        goDarkAndComeBack() // with the keyboard open
        until("the keyboard is closed") { "mInputShown=true" !in shell("dumpsys input_method") }
        until("the page is whole again") { phone.findObjects(By.scrollable(true)).all { it.visibleBounds.bottom > phone.displayHeight * 3 / 4 } }
        step("whole-page-after-a-dark-screen", "Type the 12 words")
        box(0).text = words
        tap("Open my vault")
        step("ways-in", "What else may open your vault here?")
        newPin("123456", "123456")
        step("easy-pin-refused", "Too easy to guess")
        newPin(PIN, "482914")
        step("two-different-pins", "not the same")
        newPin(PIN, PIN)
        step("pin-is-on", "A PIN is on")
        phone.pressBack() // the same as Done. It must not leave the app: that locks the vault.

        // ---- the open vault ----
        step("list", "github.com", "fixture-user", "bank.example", "fixture@example.com")
        gone("deleted.example")
        tap("Sync")
        if (Build.VERSION.SDK_INT >= 31) press { find(By.text(Pattern.compile("(?i)allow"))) } // may it use Bluetooth?
        find(By.text(Pattern.compile("Press Sync phone in Threeward.*|.*cannot do this\\."))) // the older test phones have no Bluetooth
        picture("sync")
        phone.pressBack()
        find("Search your credentials")
        box(0).text = "bank"
        gone("github.com")
        step("search", "bank.example")
        tap("bank.example")
        step("credential", "second line", "Show")
        gone("fixture-pass-2")
        tap("Show")
        step("password-shown", "fixture-pass-2", "Hide")
        val wide = isWide() // a tablet stands sideways from the start
        phone.setOrientationLeft()
        until("the screen turns") { isWide() != wide }
        Thread.sleep(1500) // the turning itself is a short film
        step("turned", "fixture-pass-2")
        phone.setOrientationNatural()
        until("the screen turns back") { isWide() == wide }

        // ---- locking, and wrong PINs ----
        leaveAndComeBack()
        step("locked-after-leaving", "Unlock with PIN")
        gone("fixture-pass-2")
        tap("Use my 12 words")
        find("Type the 12 words")
        phone.pressBack()
        if (!phone.wait(Until.hasObject(By.textContains("Unlock with PIN")), 2000)) phone.pressBack() // the first one only closed the keyboard
        unlock(WRONG_PIN)
        step("wrong-pin", "After 9 more wrong tries")
        shell("am force-stop $APP")
        openApp()
        unlock(WRONG_PIN)
        step("closing-it-wins-no-tries-back", "After 8 more wrong tries")
        unlock(PIN)
        step("opened-with-pin", "github.com")
        tap("Lock")

        // ---- other files, on top of a vault that opens ----
        choose("older.pv", NEWER)
        step("older-copy-refused", "This is an older copy")
        choose("another-vault.pv", NEWER)
        step("another-vault-refused", "That is a different vault")
        choose("cut-off.pv", NEWER)
        unlock(PIN)
        step("damaged-file", "the copy from before is back")
        unlock(PIN)
        step("the-copy-from-before-opens", "github.com")
        tap("Lock")

        // ---- ten wrong PINs ----
        for (left in 9 downTo 1) {
            unlock(WRONG_PIN)
            find("After $left more wrong")
        }
        unlock(WRONG_PIN)
        step("pin-deleted", "tenth wrong PIN", "Type the 12 words")

        // ---- forgetting ----
        tap("Forget this phone")
        step("forget-asks-first", "Forget this phone?")
        tap("Forget")
        step("forgotten", "Choose your vault file")
    }

    // ---- what a person does ----

    private fun openApp() = shell("am start -W -n $APP/.MainActivity")

    private fun leaveAndComeBack() {
        phone.pressHome()
        offTheScreen()
        openApp()
    }

    /** If the test phone has a screen lock, its PIN has to be 1234. */
    private fun goDarkAndComeBack() {
        phone.sleep()
        offTheScreen()
        phone.wakeUp()
        shell("wm dismiss-keyguard")
        if (phone.wait(Until.hasObject(By.pkg(APP)), 3000)) return
        shell("input text 1234")
        phone.pressEnter()
    }

    private fun offTheScreen() = until("the app is off the screen") { "mStopped=true" in shell("dumpsys activity $APP") }

    /**
     * The app's own button, then the phone's file picker: Downloads, and the file. It is always the only one
     * there: on Android 11 the last name of a longer list stays behind the phone's three buttons.
     */
    private fun choose(file: String, button: String) {
        shell("cp /sdcard/playtest/$file /sdcard/Download/vault.pv")
        tap(button)
        press { find(By.desc("Show roots")) }
        press { find(By.text("Downloads")); phone.findObjects(By.text("Downloads")).last() } // the one in the menu that slides in
        tap("vault.pv")
    }

    private fun newPin(first: String, second: String) {
        box(0).text = first
        box(1).text = second
        tap("Use this PIN")
    }

    /** With the keyboard, the way people do it: press the box, type, press Go. */
    private fun unlock(pin: String) {
        find("Unlock with PIN")
        press { box(0) }
        pin.forEach { phone.pressKeyCode(KeyEvent.KEYCODE_0 + it.digitToInt()) }
        phone.pressEnter()
    }

    private fun box(n: Int): UiObject2 {
        find(By.clazz(EditText::class.java))
        return phone.findObjects(By.clazz(EditText::class.java))[n]
    }

    private fun tap(text: String) = press { find(By.text(text)) }

    /** Once it stands still: a menu or a keyboard that slides in moves things, and then the finger lands beside them. */
    private fun press(what: () -> UiObject2) {
        var at = Rect()
        until("it stands still") {
            val was = at
            at = what().visibleBounds
            at == was
        }
        phone.click(at.centerX(), at.centerY())
    }

    // ---- looking ----

    /** Waits until all of this can be read on the screen, and takes a picture of it. */
    private fun step(name: String, vararg texts: String) {
        texts.forEach { find(it) }
        picture(name)
    }

    private fun picture(name: String) {
        shell("screencap -p /sdcard/playtest/pictures/%02d-$name.png".format(++steps))
    }

    private fun find(part: String) = find(By.textContains(part))

    /** Waits for it, and scrolls down for it on a small screen. */
    private fun find(what: BySelector): UiObject2 {
        repeat(6) {
            phone.wait(Until.findObject(what), 5000)?.let { return it }
            // The tallest one: the file picker also has a row of buttons that scrolls sideways.
            phone.findObjects(By.scrollable(true)).maxByOrNull { it.visibleBounds.height() }?.scroll(Direction.DOWN, 0.8f)
        }
        throw AssertionError("Never came on the screen: $what")
    }

    private fun gone(part: String) = until("this is gone: $part") { !phone.hasObject(By.textContains(part)) }

    /** Looks four times a second. Something that was redrawn between finding it and asking about it: look again. */
    private fun until(what: String, isSo: () -> Boolean) {
        repeat(80) {
            if (try { isSo() } catch (_: StaleObjectException) { false }) return
            Thread.sleep(250)
        }
        throw AssertionError("Waited 20 seconds until $what")
    }

    // ---- the phone ----

    private fun isWide() = phone.displayWidth > phone.displayHeight

    private fun shell(command: String): String = phone.executeShellCommand(command)

    private companion object {
        const val APP = "io.github.asseral1012.threeward"
        const val PIN = "482913"
        const val WRONG_PIN = "111222"

        // The two buttons that choose a file.
        const val FIRST_TIME = "Choose your vault file"
        const val NEWER = "Bring over a newer vault file"
    }
}

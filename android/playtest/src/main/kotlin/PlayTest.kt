package io.github.asseral1012.threeward.playtest

import android.view.KeyEvent
import android.widget.EditText
import androidx.test.platform.app.InstrumentationRegistry
import androidx.test.uiautomator.By
import androidx.test.uiautomator.BySelector
import androidx.test.uiautomator.Direction
import androidx.test.uiautomator.UiDevice
import androidx.test.uiautomator.UiObject2
import androidx.test.uiautomator.Until
import java.io.File
import org.junit.Assert.assertFalse
import org.junit.Test

/**
 * Walks through the whole app and checks that every screen shows what it should. A picture of each
 * step ends up in Download/playtest on the phone (black in the release build, which forbids them).
 *
 * Only for a test phone with nothing in Threeward yet. The vault is tests/fixture-vault.pv with its
 * public 12 words from tests/fixture.json: made-up data, nothing real.
 */
class PlayTest {
    private val test = InstrumentationRegistry.getInstrumentation()
    private val phone = UiDevice.getInstance(test)
    private val words = "robot update wood buffalo behind later dismiss loyal brass trust eye shadow"
    private var steps = 0

    @Test
    fun wholeApp() {
        shell("rm -rf $PICTURES")
        shell("mkdir -p $PICTURES")
        val vault = asset("fixture-vault.pv")
        toDownloads("vectors.json", asset("vectors.json"))
        toDownloads("vault.pv", vault)
        toDownloads("another-vault.pv", asset("fixture-vault-2.pv"))
        toDownloads("cut-off.pv", vault.copyOf(vault.size - 50))
        toDownloads("older.pv", vault.toString(Charsets.ISO_8859_1).replace("\"revision\":2", "\"revision\":1").toByteArray(Charsets.ISO_8859_1))

        // ---- bringing the vault over ----
        openApp()
        step("first-screen", "Choose your vault file")
        choose("vectors.json", FIRST_TIME)
        step("not-a-vault", "That is not a Threeward file")
        choose("vault.pv", FIRST_TIME)
        step("twelve-words", "Type the 12 words")

        // ---- the 12 words, then a PIN ----
        box(0).click()
        until("the keyboard is open") { "mInputShown=true" in shell("dumpsys input_method") }
        step("keyboard-open", "Your 12 words")
        box(0).text = words.replace("robot", "robit")
        tap("Open my vault")
        step("typo-is-named", "Word 1 (\"robit\")")
        leaveAndComeBack()
        box(0).click()
        phone.pressKeyCode(KeyEvent.KEYCODE_Z, KeyEvent.META_CTRL_ON) // undo
        Thread.sleep(1000)
        gone("robit")
        step("typed-words-are-gone-after-leaving", "Type the 12 words")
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
        box(0).text = "bank"
        gone("github.com")
        step("search", "bank.example")
        tap("bank.example")
        step("credential", "second line", "Show")
        gone("fixture-pass-2")
        tap("Show")
        step("password-shown", "fixture-pass-2", "Hide")
        phone.setOrientationLeft()
        until("the screen turns") { phone.displayWidth > phone.displayHeight }
        Thread.sleep(1500) // the turning itself is a short film
        step("sideways", "fixture-pass-2")
        phone.setOrientationNatural()
        until("the screen turns back") { phone.displayWidth < phone.displayHeight }

        // ---- locking, and wrong PINs ----
        leaveAndComeBack()
        step("locked-after-leaving", "Unlock with PIN")
        gone("fixture-pass-2")
        tap("Use my 12 words")
        find("Type the 12 words")
        phone.pressBack()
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
        until("the app is off the screen") { "mStopped=true" in shell("dumpsys activity $APP") }
        openApp()
    }

    /** The app's own button, then the phone's file picker: Downloads, and the file. */
    private fun choose(file: String, button: String) {
        tap(button)
        find(By.desc("Show roots")).click()
        find(By.text("Downloads")) // the menu slides in
        Thread.sleep(1000)
        phone.findObjects(By.text("Downloads")).last().click()
        find(By.text(file)).click()
    }

    private fun newPin(first: String, second: String) {
        box(0).text = first
        box(1).text = second
        tap("Use this PIN")
    }

    /** With the keyboard, the way people do it: press the box, type, press Go. */
    private fun unlock(pin: String) {
        find("Unlock with PIN")
        box(0).click()
        pin.forEach { phone.pressKeyCode(KeyEvent.KEYCODE_0 + it.digitToInt()) }
        phone.pressEnter()
    }

    private fun box(n: Int): UiObject2 {
        find(By.clazz(EditText::class.java))
        return phone.findObjects(By.clazz(EditText::class.java))[n]
    }

    private fun tap(text: String) = find(By.text(text)).click()

    // ---- looking ----

    /** Waits until all of this can be read on the screen. A picture is kept either way, so a wrong step can be seen. */
    private fun step(name: String, vararg texts: String) = try {
        texts.forEach { find(it) }
    } finally {
        shell("screencap -p $PICTURES/%02d-$name.png".format(++steps))
    }

    private fun find(part: String) = find(By.textContains(part))

    /** Waits for it, and scrolls down for it on a small screen. */
    private fun find(what: BySelector): UiObject2 {
        repeat(6) {
            phone.wait(Until.findObject(what), 5000)?.let { return it }
            phone.findObject(By.scrollable(true))?.scroll(Direction.DOWN, 0.8f)
        }
        throw AssertionError("Never came on the screen: $what")
    }

    private fun gone(part: String) = until("this is gone: $part") { !phone.hasObject(By.textContains(part)) }

    private fun until(what: String, isSo: () -> Boolean) {
        repeat(40) {
            if (isSo()) return
            Thread.sleep(500)
        }
        throw AssertionError("Waited 20 seconds until $what")
    }

    // ---- the phone ----

    private fun asset(name: String) = test.context.assets.open(name).use { it.readBytes() }

    private fun toDownloads(name: String, bytes: ByteArray) {
        val copy = File(test.context.externalCacheDir, name).apply { writeBytes(bytes) }
        shell("cp $copy /sdcard/Download/$name")
        assertFalse(name, shell("ls /sdcard/Download/$name").isBlank())
    }

    private fun shell(command: String): String = phone.executeShellCommand(command)

    private companion object {
        const val APP = "io.github.asseral1012.threeward"
        const val PICTURES = "/sdcard/Download/playtest"
        const val PIN = "482913"
        const val WRONG_PIN = "111222"

        // The two buttons that choose a file.
        const val FIRST_TIME = "Choose your vault file"
        const val NEWER = "Bring over a newer vault file"
    }
}

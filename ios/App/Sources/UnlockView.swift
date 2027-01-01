import PassVaultKit
import SwiftUI
import UniformTypeIdentifiers

@MainActor
struct UnlockView: View {
    @EnvironmentObject private var vault: PhoneVault
    @Environment(\.scenePhase) private var scenePhase

    @State private var phrase = ""
    @State private var showingPhrase = false
    @State private var pin = ""
    @State private var newPin = ""
    @State private var newPinAgain = ""
    @State private var message = ""
    @State private var busy = false
    @State private var importing = false
    @State private var confirmingForget = false

    var body: some View {
        ScrollView {
            VStack(spacing: 22) {
                Image(systemName: "lock.shield")
                    .font(.system(size: 44))
                    .foregroundStyle(.tint)
                    .padding(.top, 40)
                Text("Threeward").font(.largeTitle.weight(.semibold))

                if busy {
                    ProgressView("One moment...").padding(.top, 30)
                } else if vault.choosingWaysIn {
                    waysIn
                } else if !vault.hasVault {
                    importFirst
                } else if (vault.hasFaceId || vault.hasPin) && !showingPhrase {
                    everyday
                } else {
                    twelveWords
                }

                if !message.isEmpty {
                    Text(message)
                        .font(.footnote)
                        .foregroundStyle(.red)
                        .multilineTextAlignment(.center)
                }

                // Always there once a vault is. Without this there is no way to bring over a newer one,
                // and no way out at all if the stored one ever ends up unreadable.
                if !busy && vault.hasVault && !vault.choosingWaysIn {
                    VStack(spacing: 14) {
                        Button("Bring over a newer vault file") { chooseFile() }
                        Button("Forget this phone", role: .destructive) { confirmingForget = true }
                    }
                    .font(.footnote)
                    .padding(.top, 30)
                }
            }
            .frame(maxWidth: .infinity)
            .padding()
        }
        .scrollDismissesKeyboard(.interactively)
        // What was typed does not wait on the screen for whoever opens the app next.
        .onChange(of: scenePhase) { phase in
            if phase == .background { (phrase, pin, newPin, newPinAgain) = ("", "", "", "") }
        }
        .fileImporter(isPresented: $importing, allowedContentTypes: [UTType.data]) { bringIn($0) }
        .alert("Forget this phone?", isPresented: $confirmingForget) {
            Button("Forget", role: .destructive) {
                phrase = ""
                showingPhrase = false
                run { try vault.forgetEverything() }
            }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text("This deletes the vault copy, the \(vault.biometry.name) unlock and the PIN from this phone. Your computer, your stick and your 12 words are not touched.")
        }
    }

    // ---- first run ----

    private var importFirst: some View {
        VStack(spacing: 16) {
            note("Bring your vault over from your computer. Press Back up in Threeward there and save the file on a USB stick, then plug the stick into this phone.")

            Button("Choose your vault file") { chooseFile() }
                .buttonStyle(.borderedProminent)
        }
    }

    // ---- bringing a vault file in ----

    private func chooseFile() {
        #if DEBUG
        // Debug builds only, for the play-test in UITests. Apple's file picker is not our screen
        // and is flaky to drive, so the test starts the app with  -importVault <path>  and this
        // takes that file instead of opening the picker. It then goes through bringIn, the same
        // as a picked file. Release builds do not contain this.
        if let path = UserDefaults.standard.string(forKey: "importVault") {
            bringIn(.success(URL(fileURLWithPath: path)))
            return
        }
        #endif
        importing = true
    }

    /// Where the file picker's answer goes.
    private func bringIn(_ picked: Result<URL, Error>) {
        do {
            try vault.importVault(from: picked.get())
            message = ""
        } catch {
            message = error.localizedDescription
        }
    }

    // ---- the everyday unlock ----

    private var everyday: some View {
        VStack(spacing: 18) {
            if vault.hasFaceId {
                Button {
                    run { try await vault.openWithFaceId() }
                } label: {
                    Label("Unlock with \(vault.biometry.name)", systemImage: vault.biometry.name == "Touch ID" ? "touchid" : "faceid")
                        .frame(maxWidth: .infinity)
                }
                .buttonStyle(.borderedProminent)
                .controlSize(.large)
            }

            if vault.hasPin {
                // Side by side: below the box, the keypad would cover the button on a small iPhone.
                HStack {
                    pinField("Your PIN", $pin)
                    Button {
                        let typed = pin
                        pin = ""
                        run { try await vault.openWithPin(typed) }
                    } label: {
                        Image(systemName: "arrow.right.circle.fill").font(.title)
                    }
                    .disabled(!PinKey.length.contains(pin.count))
                    .accessibilityLabel("Unlock with PIN")
                }
            }

            Button("Use my 12 words") { showingPhrase = true }
        }
    }

    // ---- the 12 words ----

    private var twelveWords: some View {
        VStack(spacing: 14) {
            note("Type the 12 words you wrote down when you made the vault, with spaces between them.")

            TextEditor(text: $phrase)
                .font(.system(.body, design: .monospaced))
                .textInputAutocapitalization(.never)
                .autocorrectionDisabled()
                .frame(height: 96)
                .overlay(RoundedRectangle(cornerRadius: 8).stroke(Color.secondary.opacity(0.4)))
                .accessibilityLabel("Your 12 words")

            Button("Open my vault") {
                let typed = phrase
                run {
                    try await vault.openWithPhrase(typed)
                    phrase = ""
                    showingPhrase = false
                }
            }
            .buttonStyle(.borderedProminent)

            if vault.hasFaceId || vault.hasPin {
                Button("Back") {
                    showingPhrase = false
                    phrase = ""
                }
            }
        }
    }

    // ---- right after the 12 words: what else may open it on this phone ----

    private var waysIn: some View {
        VStack(spacing: 16) {
            Text("What else may open your vault here?").font(.headline)
            note("Your 12 words always do, and you can change this each time you use them. The phone's own passcode never does.")

            if vault.hasFaceId {
                isOn("\(vault.biometry.name) is on", turnOff: { vault.turnOffFaceId() })
            } else if vault.biometry.isReady {
                Button("Use \(vault.biometry.name)") { run { try vault.turnOnFaceId() } }
                    .buttonStyle(.borderedProminent)
            }

            if vault.hasPin {
                isOn("A PIN is on", turnOff: { vault.turnOffPin() })
            } else {
                pinField("A new PIN, 6 to 12 digits", $newPin)
                pinField("The same PIN again", $newPinAgain)
                Button("Use this PIN") {
                    let (first, second) = (newPin, newPinAgain)
                    newPin = ""
                    newPinAgain = ""
                    run {
                        guard first == second else { throw PhoneError("Those two PINs are not the same.") }
                        try await vault.turnOnPin(first)
                    }
                }
                .buttonStyle(.borderedProminent)
                .disabled(newPin.isEmpty || newPinAgain.isEmpty)
            }

            Button(vault.hasFaceId || vault.hasPin ? "Done" : "Not now") { vault.choosingWaysIn = false }
                .padding(.top, 8)
        }
    }

    private func isOn(_ what: String, turnOff: @escaping @MainActor () -> Void) -> some View {
        HStack(spacing: 14) {
            Text(what)
            Button("Turn off", action: turnOff)
        }
    }

    // ---- plumbing ----

    private func note(_ text: String) -> some View {
        Text(text)
            .font(.callout)
            .foregroundStyle(.secondary)
            .multilineTextAlignment(.center)
    }

    /// Digits only, shown as dots.
    private func pinField(_ label: String, _ pin: Binding<String>) -> some View {
        SecureField(label, text: pin)
            .keyboardType(.numberPad)
            // Not a password to iOS, or it may offer to keep the PIN in iCloud.
            .textContentType(.oneTimeCode)
            .textFieldStyle(.roundedBorder)
            .onChange(of: pin.wrappedValue) { typed in
                let digits = String(PinKey.digits(typed).prefix(PinKey.length.upperBound))
                if digits != typed { pin.wrappedValue = digits }
            }
    }

    /// Stays on the main actor. The slow parts push themselves off it inside PhoneVault,
    /// so nothing here ever publishes state from a background thread.
    private func run(_ work: @escaping @MainActor () async throws -> Void) {
        // Closes the keyboard, which would cover the answer.
        UIApplication.shared.sendAction(#selector(UIResponder.resignFirstResponder), to: nil, from: nil, for: nil)
        busy = true
        message = ""

        Task {
            do {
                try await work()
            } catch {
                message = error.localizedDescription
            }
            busy = false
        }
    }
}

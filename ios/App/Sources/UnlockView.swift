import PassVaultKit
import SwiftUI
import UniformTypeIdentifiers

@MainActor
struct UnlockView: View {
    @EnvironmentObject private var vault: PhoneVault

    @State private var phrase = ""
    @State private var showingPhrase = false
    @State private var pin = ""
    @State private var newPin = ""
    @State private var newPinAgain = ""
    @AccessibilityFocusState private var isReadingNews: Bool
    @State private var busy = false
    @State private var importing = false
    @State private var confirmingForget = false
    @State private var showingAbout = false

    /// The box for the 12 words grows with the text size.
    @ScaledMetric private var wordsHeight = 96.0

    var body: some View {
        ScrollViewReader { page in
            ScrollView {
                VStack(spacing: 22) {
                    // Side by side: on a small iPhone the keyboard would otherwise cover the button under a box.
                    HStack(spacing: 14) {
                        Image(decorative: "Logo")
                        Text("Threeward")
                            .font(.largeTitle.weight(.semibold))
                            .lineLimit(1)
                            .minimumScaleFactor(0.5)
                    }
                    .padding(.top, 16)
                    .id("title")

                    // Up here it is in view on a small iPhone too.
                    if let news = vault.news {
                        Text(news.text)
                            .font(.callout)
                            .foregroundStyle(news.isGood ? .green : .red)
                            .multilineTextAlignment(.center)
                            .accessibilityFocused($isReadingNews)
                    }

                    Group {
                        if let question = vault.question {
                            MayGo(question: question)
                        } else if busy {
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
                    }
                    // New boxes after every lock. An old one remembers what was typed in it, and shaking the
                    // phone brings that back.
                    .id(vault.generation)

                    if !busy && !vault.choosingWaysIn {
                        VStack(spacing: 0) {
                            // Always there once a vault is. Without this there is no way to bring over a newer one,
                            // and no way out at all if the stored one ever ends up unreadable.
                            if vault.hasVault {
                                Button("Bring over a newer vault file") { chooseFile() }
                                Button("Forget this phone", role: .destructive) { confirmingForget = true }
                            }
                            Button("About Threeward") { showingAbout = true }
                        }
                        .font(.subheadline)
                        .padding(.top, 20)
                    }
                }
                .frame(maxWidth: .infinity)
                .padding()
                .buttonStyle(QuietButton())
            }
            // Not onChange: this page can also come up with a message on it.
            .task(id: vault.news) {
                page.scrollTo("title", anchor: .top)
                isReadingNews = vault.news != nil   // VoiceOver goes to it, and so reads it out
            }
        }
        .background(Color("Void"))
        .scrollDismissesKeyboard(.interactively)
        // What was typed is gone once the app leaves the screen, like everything else lock() clears.
        .onChange(of: vault.generation) { _ in (phrase, pin, newPin, newPinAgain) = ("", "", "", "") }
        .fileImporter(isPresented: $importing, allowedContentTypes: [UTType.data]) { bringIn($0) }
        .sheet(isPresented: $showingAbout) { AboutView() }
        .alert("Forget this phone?", isPresented: $confirmingForget) {
            Button("Forget", role: .destructive) {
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
                .buttonStyle(MainButton())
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
        run {
            try vault.importVault(from: picked.get())
            let next = vault.hasFaceId || vault.hasPin ? "" : " Open it with your 12 words."
            vault.news = News(text: "The vault file is in." + next)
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
                .buttonStyle(MainButton())
            }

            if vault.hasPin {
                // Side by side: below the box, the keypad would cover the button on a small iPhone.
                HStack {
                    PinField(label: "Your PIN", pin: $pin)
                    Button {
                        let typed = pin
                        pin = ""
                        run { try await vault.openWithPin(typed) }
                    } label: {
                        Image(systemName: "arrow.right.circle.fill").font(.largeTitle)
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
                .scrollContentBackground(.hidden)
                .frame(height: wordsHeight)
                .box()
                .accessibilityLabel("Your 12 words")

            Button("Open my vault") {
                let typed = phrase
                run {
                    try await vault.openWithPhrase(typed)
                    phrase = ""
                    showingPhrase = false
                }
            }
            .buttonStyle(MainButton())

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
                Button("Use \(vault.biometry.name)") { run { try await vault.turnOnFaceId() } }
                    .buttonStyle(MainButton())
            }

            if vault.hasPin {
                isOn("A PIN is on", turnOff: { vault.turnOffPin() })
            } else {
                PinField(label: "New PIN, 6 to 12 digits", pin: $newPin)
                PinField(label: "New PIN again", pin: $newPinAgain)
                Button("Use this PIN") {
                    let (first, second) = (newPin, newPinAgain)
                    newPin = ""
                    newPinAgain = ""
                    run {
                        guard first == second else { throw PhoneError("Those two PINs are not the same.") }
                        try await vault.turnOnPin(first)
                    }
                }
                .buttonStyle(MainButton())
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

    /// Stays on the main actor. The slow parts push themselves off it inside PhoneVault,
    /// so nothing here ever publishes state from a background thread.
    private func run(_ work: @escaping @MainActor () async throws -> Void) {
        // Closes the keyboard, which would cover the answer.
        UIApplication.shared.sendAction(#selector(UIResponder.resignFirstResponder), to: nil, from: nil, for: nil)
        busy = true
        vault.news = nil

        Task {
            do {
                try await work()
            } catch is CancellationError {
                // It was locked while it asked something. That is no mistake.
            } catch {
                vault.news = News(text: error.localizedDescription, isGood: false)
            }
            busy = false
        }
    }
}

/// Digits only, shown as dots.
private struct PinField: View {
    let label: String
    @Binding var pin: String
    @FocusState private var typing: Bool

    var body: some View {
        SecureField(label, text: $pin)
            .focused($typing)
            .keyboardType(.numberPad)
            // Not a password to iOS, or it may offer to keep the PIN in iCloud.
            .textContentType(.oneTimeCode)
            .onChange(of: pin) { typed in
                let digits = String(PinKey.digits(typed).prefix(PinKey.length.upperBound))
                if digits != typed { pin = digits }
            }
            .box()
            // The whole box, not only the line of text in it.
            .onTapGesture { typing = true }
    }
}

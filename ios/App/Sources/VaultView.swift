import PassVaultKit
import SwiftUI
import UIKit
import UniformTypeIdentifiers

struct VaultView: View {
    @EnvironmentObject private var vault: PhoneVault
    @State private var toast = ""

    var body: some View {
        NavigationStack {
            Group {
                if vault.shown.isEmpty {
                    // ContentUnavailableView would be neater but it is iOS 17 only.
                    VStack(spacing: 10) {
                        Image(systemName: "key").font(.largeTitle)
                        Text(vault.search.isEmpty ? "Nothing saved yet" : "Nothing matches that")
                    }
                    .foregroundStyle(.secondary)
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                } else {
                    ScrollViewReader { list in
                        List(vault.shown) { entry in
                            NavigationLink {
                                EntryView(entry: entry, toast: $toast)
                            } label: {
                                VStack(alignment: .leading, spacing: 3) {
                                    Text(entry.name).fontWeight(.medium)
                                    if !entry.who.isEmpty {
                                        Text(entry.who).font(.caption).foregroundStyle(.secondary)
                                    }
                                }
                            }
                            .listRowBackground(Color("Raised"))
                        }
                        .onVoid()
                        // A new search starts at the top.
                        .onChange(of: vault.search) { _ in
                            if let first = vault.shown.first { list.scrollTo(first.id) }
                        }
                    }
                }
            }
            .background(Color("Void"))
            .searchable(text: $vault.search, prompt: "Search your credentials")
            // Names of sites are not words: "hsbc" must not become "has".
            .autocorrectionDisabled()
            .textInputAutocapitalization(.never)
            .navigationTitle("Threeward")
            .toolbar {
                // .topBarTrailing is iOS 17 only.
                ToolbarItemGroup(placement: .navigationBarTrailing) {
                    NavigationLink("Sync") { SyncView() }
                    Button("Lock") { vault.lock() }
                }
            }
            .safeAreaInset(edge: .bottom) {
                if !toast.isEmpty {
                    Text(toast)
                        .font(.footnote)
                        .foregroundStyle(.green)
                        .box()
                        .padding(.horizontal)
                        .padding(.bottom, 6)
                }
            }
        }
    }
}

struct EntryView: View {
    let entry: Entry
    @Binding var toast: String

    @State private var showingPassword = false
    @Environment(\.dynamicTypeSize) private var textSize

    /// The buttons stand beside the text. With very large text they would leave it no room, so then they go below it.
    private var row: AnyLayout {
        textSize.isAccessibilitySize ? AnyLayout(VStackLayout(alignment: .leading)) : AnyLayout(HStackLayout())
    }

    var body: some View {
        List {
            Group {
                if let username = entry.username, !username.isEmpty {
                    field("Username", username)
                }
                if let email = entry.email, !email.isEmpty {
                    field("Email", email)
                }
                if let password = entry.password, !password.isEmpty {
                    Section("Password") {
                        row {
                            Text(showingPassword ? breakable(password) : String(repeating: "\u{2022}", count: 10))
                                .font(.system(.body, design: .monospaced))
                                .frame(maxWidth: .infinity, alignment: .leading)
                                .accessibilityLabel(showingPassword ? password : "hidden")
                            HStack {
                                Button {
                                    showingPassword.toggle()
                                    say(showingPassword ? "Password shown" : "Password hidden")
                                } label: {
                                    Image(systemName: showingPassword ? "eye.slash" : "eye")
                                }
                                // What VoiceOver says, and what the play-test taps.
                                .accessibilityLabel(showingPassword ? "Hide password" : "Show password")
                                copyButton("Password", password)
                            }
                        }
                    }
                }
                if let notes = entry.notes, !notes.isEmpty {
                    Section("Notes") {
                        // Long codes only: other words may have their hyphen.
                        Text(notes.replacing(#/\S{16,}/#) { breakable($0.output) })
                            .accessibilityLabel(notes)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .environment(\.layoutDirection, startsRightToLeft(notes) ? .rightToLeft : .leftToRight)
                    }
                }

                Section {
                    Text("Read only on the phone. Change credentials on your computer, then press Sync on both.")
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
            }
            .listRowBackground(Color("Raised"))
        }
        .onVoid()
        .buttonStyle(QuietButton())
        .navigationTitle(entry.name)
        .navigationBarTitleDisplayMode(.inline)
    }

    private func field(_ label: String, _ value: String) -> some View {
        Section(label) {
            row {
                Text(breakable(value))
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .accessibilityLabel(value)
                copyButton(label, value)
            }
        }
    }

    /// iOS puts a hyphen into a long word where a line ends, and in a password that reads like a part of it. It
    /// does not if every letter is followed by U+200B: no width, but a line may end there. From Hebrew and Arabic
    /// on, letters are left as they are: they get no hyphens, and Arabic ones would come apart.
    private func breakable(_ word: some StringProtocol) -> String {
        word.map { $0 < "\u{590}" ? "\($0)\u{200B}" : "\($0)" }.joined()
    }

    /// Arabic with an English name in it is only readable from right to left. The first letter decides, as in the
    /// Android app.
    private func startsRightToLeft(_ text: String) -> Bool {
        guard let first = text.unicodeScalars.first(where: \.properties.isAlphabetic) else { return false }
        // Hebrew, Arabic and their neighbours, and the older forms of the same letters.
        return (0x590...0x8FF).contains(first.value) || (0xFB1D...0xFEFC).contains(first.value)
    }

    private func copyButton(_ label: String, _ value: String) -> some View {
        Button {
            copy(value, label)
        } label: {
            Image(systemName: "doc.on.doc")
        }
        .accessibilityLabel("Copy \(label.lowercased())")
    }

    /// VoiceOver does not say by itself what a button has changed elsewhere on the screen.
    private func say(_ text: String) {
        UIAccessibility.post(notification: .announcement, argument: text)
    }

    /// iOS can expire a clipboard item by itself, which is better than us trying to wipe it
    /// later - it works even if the app has been closed by then.
    private func copy(_ value: String, _ what: String) {
        // .localOnly keeps it off Universal Clipboard. Without it the password lands on
        // every Mac and iPad on the same Apple ID, where this phone's 20-second expiry
        // does not reach it and the message below would be a lie.
        UIPasteboard.general.setItems(
            [[UTType.utf8PlainText.identifier: value]],
            options: [.expirationDate: Date().addingTimeInterval(20), .localOnly: true]
        )
        toast = "\(what) copied - the clipboard clears in 20 seconds"
        say(toast)

        Task { @MainActor in
            try? await Task.sleep(nanoseconds: 4_000_000_000)
            toast = ""
        }
    }
}

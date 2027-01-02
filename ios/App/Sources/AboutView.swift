import SwiftUI

/// Which version this is, and whose work is inside. The licences ask for their texts to go with every copy.
struct AboutView: View {
    @Environment(\.dismiss) private var dismiss

    private static let lines: [Substring] = {
        let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? ""
        let notices = try! String(contentsOf: Bundle.main.url(forResource: "NOTICES", withExtension: "txt")!, encoding: .utf8)
        return ("Version \(version)\n\n" + notices).split(omittingEmptySubsequences: false, whereSeparator: \.isNewline)
    }()

    var body: some View {
        NavigationStack {
            ScrollView {
                LazyVStack(alignment: .leading, spacing: 4) {
                    ForEach(Self.lines.indices, id: \.self) { Text(Self.lines[$0]) }
                }
                .font(.callout)
                .padding()
            }
            .background(Color("Void"))
            .navigationTitle("About Threeward")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar { Button("Done") { dismiss() } }
        }
    }
}

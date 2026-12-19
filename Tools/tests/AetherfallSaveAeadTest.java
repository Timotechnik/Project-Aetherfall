package com.aetherfall.security;

import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.SecureRandom;
import java.util.Arrays;
import javax.crypto.SecretKey;
import javax.crypto.spec.SecretKeySpec;

public final class AetherfallSaveAeadTest {
    public static void main(String[] args) throws Exception {
        byte[] keyBytes = new byte[32];
        new SecureRandom().nextBytes(keyBytes);
        SecretKey key = new SecretKeySpec(keyBytes, "AES");
        byte[] plaintext = "{\"playerHealth\":73,\"missionProgress\":[]}".getBytes(StandardCharsets.UTF_8);
        byte[] associatedData = "AetherfallSave:v3:revision:7".getBytes(StandardCharsets.UTF_8);

        byte[] encrypted = AetherfallSaveAead.encrypt(plaintext, key, associatedData);
        byte[] secondEncryption = AetherfallSaveAead.encrypt(plaintext, key, associatedData);
        require(!Arrays.equals(plaintext, encrypted), "plaintext is not stored as ciphertext");
        require(!Arrays.equals(encrypted, secondEncryption), "each encryption uses a fresh IV");
        require(Arrays.equals(plaintext, AetherfallSaveAead.decrypt(encrypted, key, associatedData)),
                "authenticated encryption round-trip");

        byte[] changedCiphertext = encrypted.clone();
        changedCiphertext[changedCiphertext.length - 1] ^= 1;
        expectFailure(() -> AetherfallSaveAead.decrypt(changedCiphertext, key, associatedData),
                "ciphertext tampering is rejected");
        expectFailure(() -> AetherfallSaveAead.decrypt(encrypted, key,
                        "AetherfallSave:v3:revision:8".getBytes(StandardCharsets.UTF_8)),
                "revision/AAD tampering is rejected");
        byte[] wrongKeyBytes = new byte[32];
        new SecureRandom().nextBytes(wrongKeyBytes);
        expectFailure(() -> AetherfallSaveAead.decrypt(encrypted,
                        new SecretKeySpec(wrongKeyBytes, "AES"), associatedData),
                "unknown key is rejected");
        byte[] unsupportedVersion = encrypted.clone();
        unsupportedVersion[0] = 2;
        expectFailure(() -> AetherfallSaveAead.decrypt(unsupportedVersion, key, associatedData),
                "unknown envelope version is rejected");
        expectFailure(() -> AetherfallSaveAead.decrypt(new byte[8], key, associatedData),
                "truncated envelope is rejected");

        System.out.println("Aetherfall save AES-GCM PASS: round-trip, unique IV, tamper, AAD, key and framing");
    }

    private static void expectFailure(CheckedAction action, String message) throws Exception {
        try {
            action.run();
        } catch (GeneralSecurityException | IllegalArgumentException expected) {
            return;
        }
        throw new AssertionError(message);
    }

    private static void require(boolean condition, String message) {
        if (!condition) throw new AssertionError(message);
    }

    private interface CheckedAction {
        void run() throws Exception;
    }
}
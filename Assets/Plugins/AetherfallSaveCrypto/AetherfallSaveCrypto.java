package com.aetherfall.security;

import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.Base64;
import java.nio.charset.StandardCharsets;
import java.security.Key;
import java.security.KeyStore;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;

public final class AetherfallSaveCrypto {
    private static final String KEY_ALIAS = "aetherfall_save_aes_gcm_v1";
    private static final String ANDROID_KEYSTORE = "AndroidKeyStore";

    private AetherfallSaveCrypto() {
    }

    public static String encrypt(String plaintext, String associatedData) {
        try {
            byte[] encrypted = AetherfallSaveAead.encrypt(
                    plaintext.getBytes(StandardCharsets.UTF_8), loadOrCreateKey(),
                    associatedData.getBytes(StandardCharsets.UTF_8));
            return Base64.encodeToString(encrypted, Base64.NO_WRAP);
        } catch (Exception exception) {
            throw new IllegalStateException("Save encryption unavailable", exception);
        }
    }

    public static String decrypt(String encryptedPayload, String associatedData) {
        try {
            byte[] decrypted = AetherfallSaveAead.decrypt(
                    Base64.decode(encryptedPayload, Base64.NO_WRAP), loadOrCreateKey(),
                    associatedData.getBytes(StandardCharsets.UTF_8));
            return new String(decrypted, StandardCharsets.UTF_8);
        } catch (Exception exception) {
            throw new IllegalStateException("Save decryption unavailable", exception);
        }
    }

    public static boolean deleteKey() {
        try {
            KeyStore keyStore = KeyStore.getInstance(ANDROID_KEYSTORE);
            keyStore.load(null);
            if (keyStore.containsAlias(KEY_ALIAS)) keyStore.deleteEntry(KEY_ALIAS);
            return !keyStore.containsAlias(KEY_ALIAS);
        } catch (Exception exception) {
            throw new IllegalStateException("Save key deletion unavailable", exception);
        }
    }

    private static SecretKey loadOrCreateKey() throws Exception {
        KeyStore keyStore = KeyStore.getInstance(ANDROID_KEYSTORE);
        keyStore.load(null);
        Key existing = keyStore.getKey(KEY_ALIAS, null);
        if (existing != null) {
            if (!(existing instanceof SecretKey)) {
                throw new IllegalStateException("Unexpected key type for save encryption");
            }
            return (SecretKey) existing;
        }

        KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, ANDROID_KEYSTORE);
        generator.init(new KeyGenParameterSpec.Builder(KEY_ALIAS,
                KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .setRandomizedEncryptionRequired(true)
                .setUserAuthenticationRequired(false)
                .build());
        return generator.generateKey();
    }
}
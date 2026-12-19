package com.aetherfall.security;

import java.security.GeneralSecurityException;
import javax.crypto.Cipher;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

public final class AetherfallSaveAead {
    private static final byte FORMAT_VERSION = 1;
    private static final int IV_BYTES = 12;
    private static final int TAG_BITS = 128;
    private static final int TAG_BYTES = TAG_BITS / 8;

    private AetherfallSaveAead() {
    }

    public static byte[] encrypt(byte[] plaintext, SecretKey key, byte[] associatedData)
            throws GeneralSecurityException {
        requireInputs(plaintext, key, associatedData);
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.ENCRYPT_MODE, key);
        byte[] iv = cipher.getIV();
        if (iv == null || iv.length != IV_BYTES) {
            throw new GeneralSecurityException("AES-GCM provider returned an unsupported IV length");
        }
        cipher.updateAAD(associatedData);
        byte[] ciphertext = cipher.doFinal(plaintext);
        byte[] envelope = new byte[1 + iv.length + ciphertext.length];
        envelope[0] = FORMAT_VERSION;
        System.arraycopy(iv, 0, envelope, 1, iv.length);
        System.arraycopy(ciphertext, 0, envelope, 1 + iv.length, ciphertext.length);
        return envelope;
    }

    public static byte[] decrypt(byte[] envelope, SecretKey key, byte[] associatedData)
            throws GeneralSecurityException {
        if (envelope == null || envelope.length < 1 + IV_BYTES + TAG_BYTES ||
                envelope[0] != FORMAT_VERSION) {
            throw new IllegalArgumentException("Unsupported or truncated save envelope");
        }
        if (key == null || associatedData == null) {
            throw new IllegalArgumentException("Save key and associated data are required");
        }
        byte[] iv = new byte[IV_BYTES];
        System.arraycopy(envelope, 1, iv, 0, iv.length);
        byte[] ciphertext = new byte[envelope.length - 1 - IV_BYTES];
        System.arraycopy(envelope, 1 + IV_BYTES, ciphertext, 0, ciphertext.length);
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.DECRYPT_MODE, key, new GCMParameterSpec(TAG_BITS, iv));
        cipher.updateAAD(associatedData);
        return cipher.doFinal(ciphertext);
    }

    private static void requireInputs(byte[] plaintext, SecretKey key, byte[] associatedData) {
        if (plaintext == null || key == null || associatedData == null) {
            throw new IllegalArgumentException("Save plaintext, key and associated data are required");
        }
    }
}
ALTER TABLE public.lesson_plans
    ADD COLUMN IF NOT EXISTS image_url text,
    ADD COLUMN IF NOT EXISTS video_url text;

INSERT INTO storage.buckets (id, name, public, file_size_limit, allowed_mime_types)
VALUES (
    'lesson-media',
    'lesson-media',
    true,
    52428800,
    ARRAY[
        'image/jpeg',
        'image/png',
        'image/webp',
        'image/heic',
        'image/heif',
        'video/mp4',
        'video/quicktime',
        'video/x-m4v',
        'video/webm',
        'video/3gpp'
    ]::text[]
)
ON CONFLICT (id) DO UPDATE SET
    public = EXCLUDED.public,
    file_size_limit = EXCLUDED.file_size_limit,
    allowed_mime_types = EXCLUDED.allowed_mime_types;

DROP POLICY IF EXISTS lesson_media_authenticated_upload_own_folder ON storage.objects;
CREATE POLICY lesson_media_authenticated_upload_own_folder
    ON storage.objects
    FOR INSERT
    TO authenticated
    WITH CHECK (
        bucket_id = 'lesson-media'
        AND (storage.foldername(name))[1] = auth.uid()::text
    );

DROP POLICY IF EXISTS lesson_media_authenticated_update_own_folder ON storage.objects;
CREATE POLICY lesson_media_authenticated_update_own_folder
    ON storage.objects
    FOR UPDATE
    TO authenticated
    USING (
        bucket_id = 'lesson-media'
        AND (storage.foldername(name))[1] = auth.uid()::text
    )
    WITH CHECK (
        bucket_id = 'lesson-media'
        AND (storage.foldername(name))[1] = auth.uid()::text
    );

DROP POLICY IF EXISTS lesson_media_authenticated_delete_own_folder ON storage.objects;
CREATE POLICY lesson_media_authenticated_delete_own_folder
    ON storage.objects
    FOR DELETE
    TO authenticated
    USING (
        bucket_id = 'lesson-media'
        AND (storage.foldername(name))[1] = auth.uid()::text
    );

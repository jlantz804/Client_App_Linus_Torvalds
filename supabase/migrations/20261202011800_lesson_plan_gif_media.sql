ALTER TABLE public.lesson_plans
    ADD COLUMN IF NOT EXISTS gif_url text;

UPDATE storage.buckets
SET public = true,
    file_size_limit = 52428800,
    allowed_mime_types = ARRAY[
        'image/jpeg',
        'image/png',
        'image/webp',
        'image/heic',
        'image/heif',
        'image/gif'
    ]::text[]
WHERE id = 'lesson-media';

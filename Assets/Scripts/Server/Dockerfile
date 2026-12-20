FROM python:3.12-slim
ENV PYTHONUNBUFFERED=1 PYTHONDONTWRITEBYTECODE=1 DUEL_BIND=0.0.0.0 PORT=8766
WORKDIR /app/Assets/Scripts/Server
COPY Scripts/Server/requirements.txt ./
RUN python -m pip install --no-cache-dir -r requirements.txt
COPY Scripts/Server/duel.py Scripts/Server/computer.py Scripts/Server/language.py Scripts/Server/english.txt ./
COPY Scripts/Server/Resources/EnglishLessons.txt Scripts/Server/Resources/DuelPhonicsWords.txt Scripts/Server/Resources/DuelCourses.txt Scripts/Server/Resources/DuelScenes.txt Scripts/Server/Resources/CardSounds.txt Scripts/Server/Resources/BuildWords.txt ./Resources/
COPY Resources/Language/ /app/Assets/Resources/Language/
USER 10001:10001
EXPOSE 8766
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s CMD ["python","-c","import os,urllib.request; urllib.request.urlopen('http://127.0.0.1:'+os.environ.get('PORT','8766')+'/health', timeout=3).close()"]
CMD ["python","duel.py"]

